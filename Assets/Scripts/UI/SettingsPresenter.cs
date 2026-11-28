using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Utility Settings/Options screen — audio, notifications, reduced motion, language, logout.</summary>
    public class SettingsPresenter : MonoBehaviour
    {
        /// <summary>Open/close canvas fade duration (seconds). Reduced motion / EditMode snap to zero.</summary>
        public const float TransitionDurationSeconds = 0.18f;

        /// <summary>
        /// Main-row actionable controls on Settings (Back + Audio + Notifications + Reduced Motion +
        /// Logout). Language chips are a single preference surface, not extra main rows. Secondary
        /// IA ceiling is 10; this stays under it.
        /// </summary>
        public const int MainActionableControlCeiling = 10;
        public const int MainActionableControlCount = 5;

        private GameObject _canvasObj;
        private CanvasGroup _canvasGroup;
        private Action _onBackToHome;
        private Action<string> _onLogoutCompleted;
        private CancellationTokenSource _transitionCts;
        private Task _openTransitionTask = Task.CompletedTask;
        private bool _backInFlight;
        private bool _backFadeCompletedBeforeTeardown;

        private Text _audioValueText;
        private Text _notificationsValueText;
        private Text _reduceMotionValueText, _skipSpellValueText;      // CR-646
        private readonly System.Collections.Generic.List<Image> _textSizeImages = new System.Collections.Generic.List<Image>();      // CR-864
        private readonly System.Collections.Generic.List<Text> _textSizeLabels = new System.Collections.Generic.List<Text>();

        /// <summary>CR-864: the chosen TEXT SIZE chip uses the primary header art and gold text, the others the grey one.</summary>
        private void RefreshTextSizeChips()
        {
            int cur = TextSizeStep.Current;
            for (int i = 0; i < _textSizeImages.Count; i++)
            {
                bool on = i == cur;
                if (_textSizeImages[i] != null) { _textSizeImages[i].sprite = Guild3D.Get(Guild3D.Settings, on ? "Header_Primary" : "Header_Secondary_Grey"); _textSizeImages[i].color = Color.white; }
                if (_textSizeLabels[i] != null) { _textSizeLabels[i].fontStyle = on ? FontStyle.Bold : FontStyle.Normal; _textSizeLabels[i].color = on ? Gold3 : Dim3; }
            }
        }
        private Text _languageValueText;
        private Text _statusText;
        private readonly System.Collections.Generic.List<Button> _languageOptionButtons =
            new System.Collections.Generic.List<Button>();
        private readonly System.Collections.Generic.List<Text> _languageOptionLabels =
            new System.Collections.Generic.List<Text>();
        private readonly System.Collections.Generic.List<Image> _languageOptionImages =
            new System.Collections.Generic.List<Image>();

        private Action _onReplayTutorial;
        private GameObject _testerToolsSheet;

        /// <summary>onReplayTutorial (optional): shows REPLAY TUTORIAL on the Account row so an existing save can rerun the
        /// tutorial without resetting any progress.</summary>
        public void Initialize(Action onBackToHome, Action<string> onLogoutCompleted = null, Action onReplayTutorial = null)
        {
            _onBackToHome = onBackToHome;
            _onLogoutCompleted = onLogoutCompleted;
            _onReplayTutorial = onReplayTutorial;
            StringTable.SetLanguage(StringTable.Pick(SaveManager.SaveData != null ? SaveManager.SaveData.preferredLanguageCode : null, StringTable.DeviceCode()));      // CR-250
            BuildUI();
            RefreshAllRows();
        }

        public GameObject CanvasObjectForTests => _canvasObj;
        public float CanvasAlphaForTests => _canvasGroup != null ? _canvasGroup.alpha : -1f;
        public bool BackFadeCompletedBeforeTeardownForTests => _backFadeCompletedBeforeTeardown;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;

        /// <summary>Reduced motion collapses requested seconds to 0; otherwise preserves non-negative duration.</summary>
        public static float ResolveTransitionDurationSeconds(float requestedSeconds, bool reduceMotion) =>
            reduceMotion ? 0f : Mathf.Max(0f, requestedSeconds);

        public Task WaitForOpenTransitionForTests() => _openTransitionTask ?? Task.CompletedTask;

        public Task PressBackForTests() => HandleBackAsync();


        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            PlayerProfile profile = SaveManager.SaveData;
            if (profile != null)
                PlayerSettingsService.ApplyFromProfile(profile);

            Canvas canvas = UISharedFoundation.CreateScreenCanvas("SettingsCanvas", new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            _canvasObj.AddComponent<CanvasGroup>();
            _canvasObj.AddComponent<UITransitionDriver>().Begin(true, false);
            CinzelScreenSkin.Attach(_canvasObj); // MS-28: Cinzel face, 22 px floor
            ScreenMotion.Attach(_canvasObj.transform, AmbientPreset.WarmDust);
            MotionKitDepth.Attach(_canvasObj.transform);

            canvas.sortingOrder = 150;      // MT-69: a popup over the live scene, above the screens it was opened from

            BuildHeader();
            BuildForm();
            Transform hdr = _canvasObj.transform.Find("SettingsHeader"); if (hdr != null) hdr.SetAsLastSibling();      // the Back button stays above the painted panels
            BeginOpenTransition();
        }

        private void BeginOpenTransition()
        {
            if (_canvasObj == null) return;
            _canvasGroup = _canvasObj.GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
                _canvasGroup = _canvasObj.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = true;
            _canvasGroup.interactable = true;
            _openTransitionTask = FadeCanvasToAsync(1f);
        }

        private async Task HandleBackAsync()
        {
            if (_backInFlight) return;
            _backInFlight = true;
            _backFadeCompletedBeforeTeardown = false;
            try
            {
                await FadeCanvasToAsync(0f).ConfigureAwait(true);
                _backFadeCompletedBeforeTeardown =
                    _canvasObj != null && _canvasGroup != null && Mathf.Approximately(_canvasGroup.alpha, 0f);
                Action onBack = _onBackToHome;
                TeardownUI();
                onBack?.Invoke();
            }
            finally
            {
                _backInFlight = false;
            }
        }

        private async Task FadeCanvasToAsync(float targetAlpha)
        {
            CancelActiveTransition();
            if (_canvasGroup == null) return;

            _transitionCts = new CancellationTokenSource();
            CancellationToken ct = _transitionCts.Token;
            float duration = ResolveTransitionDurationSeconds(
                TransitionDurationSeconds, MotionPolicy.ReduceMotion);
            float startAlpha = _canvasGroup.alpha;

            // EditMode cannot drive frame-timed fades; reduced motion also snaps immediately.
            if (duration <= 0f || !Application.isPlaying)
            {
                if (!ct.IsCancellationRequested)
                    _canvasGroup.alpha = targetAlpha;
                return;
            }

            float elapsed = 0f;
            try
            {
                while (elapsed < duration)
                {
                    ct.ThrowIfCancellationRequested();
                    elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(elapsed / duration);
                    _canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, u);
                    await Task.Yield();
                }

                if (!ct.IsCancellationRequested)
                    _canvasGroup.alpha = targetAlpha;
            }
            catch (OperationCanceledException)
            {
                // Teardown / duplicate cancel — safe no-op.
            }
        }

        private void CancelActiveTransition()
        {
            if (_transitionCts == null) return;
            try { _transitionCts.Cancel(); }
            catch (ObjectDisposedException) { /* already disposed */ }
            _transitionCts.Dispose();
            _transitionCts = null;
        }

        private void BuildHeader()
        {
            GameObject topBar = new GameObject("SettingsHeader", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(_canvasObj.transform, false);
            Image topBg = topBar.GetComponent<Image>();
            topBg.raycastTarget = false;
            topBg.color = new Color(0.06f, 0.06f, 0.1f, 0.92f);

            // CC12-UIUX-METAGAME-HANDOFF-047: header inset to the safe-area band (48,32,1824,88)
            // instead of spanning the full canvas width.
            RectTransform topRect = topBar.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(PopX / 1920f, 1f - (PopY + 96f) / 1080f);
            topRect.anchorMax = new Vector2((PopX + PopW) / 1920f, 1f - PopY / 1080f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.offsetMin = topRect.offsetMax = Vector2.zero;

            // MS-28: the approved title plaque behind the title (kit piece, drawn under the header content).
            // WH-66: UX73 has no title plaque; the title text is kept (disabled) so the header structure is unchanged
            topBg.color = Color.clear;

            // Title first (non-raycast) so it cannot steal taps from BACK on 1920x1080.
            Text title = UISharedFoundation.CreateText(topBar.transform, "Title", StringTable.T("settings.title", "SETTINGS"),
                UITextRole.Display, TextAnchor.MiddleLeft, new Color(0.95f, 0.92f, 0.82f), true,
                new Vector2(300f, 44f));
            title.fontSize = 36;
            title.horizontalOverflow = HorizontalWrapMode.Wrap; title.verticalOverflow = VerticalWrapMode.Overflow;
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 18; title.resizeTextMaxSize = 30; title.verticalOverflow = VerticalWrapMode.Truncate;      // CR-625: the title stays inside its 560 x 56 box in the panel
            title.raycastTarget = false;
            title.enabled = true;
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0.5f, 0.5f);
            titleRect.anchorMax = new Vector2(0.5f, 0.5f);
            titleRect.pivot = new Vector2(0.5f, 0.5f);
            titleRect.anchorMin = titleRect.anchorMax = titleRect.pivot = new Vector2(0.5f, 0.5f);
            titleRect.anchoredPosition = new Vector2(200f, -36f);      // CR-622: inside the right panel (centre x 1160, y about 124), clear of the frame border it used to cross
            titleRect.sizeDelta = new Vector2(560f, 56f);
            title.alignment = TextAnchor.MiddleCenter;

            // The one shared Back (48,32 160x96); drawn last for input priority.
            Button backBtn = UiBackButton.Create(topBar.transform, () => _ = HandleBackAsync(), "Btn_Back");
            // UX73 places BACK in the global safe-area corner, not at the popup header's right edge.
            RectTransform backRt = backBtn.GetComponent<RectTransform>();
            backRt.anchorMin = backRt.anchorMax = backRt.pivot = new Vector2(0f, 1f);
            backRt.anchoredPosition = new Vector2(UiBackButton.LeftPx - PopX, -(UiBackButton.TopPx - PopY));
            backRt.sizeDelta = new Vector2(UiBackButton.WidthPx, UiBackButton.HeightPx);
            backBtn.transform.SetAsLastSibling();
            Text backLabel = backBtn.transform.Find("Text")?.GetComponent<Text>();
            if (backLabel != null)
            {
                backLabel.enabled = true;
                backLabel.font = HomeArtBoundLayout.CinzelBold(); // Cinzel, not the default Arial
                backLabel.text = StringTable.T("settings.back", "BACK");
                backLabel.fontSize = 22;
                // Btn_Back is 160x96 at the safe-area origin; keep the label wholly
                // inside its plate and leave the baked arrow clear on the left.
                backLabel.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                backLabel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                backLabel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                backLabel.rectTransform.anchoredPosition = Vector2.zero;
                backLabel.rectTransform.sizeDelta = new Vector2(108f, 32f);
            }
            RectTransform backIcon = backBtn.transform.Find("Icon") as RectTransform;
            if (backIcon != null) backIcon.gameObject.SetActive(false);
            BuildHeaderFeedback(topBar.transform);
            backBtn.transform.SetAsLastSibling();
        }

        /// <summary>CR-612 (P612): SEND FEEDBACK at the top right of the Settings header, so it is one tap from the screen the Home menu button opens (it was three: menu, HELP, SEND FEEDBACK). Same action as the HELP row: <see cref="MyriadOfDragons.Metagame.FeedbackLink.OpenForm"/>; absent when the feedback URL is empty.</summary>
        private void BuildHeaderFeedback(Transform topBar)
        {
            if (!MyriadOfDragons.Metagame.FeedbackLink.Available(MyriadOfDragons.Metagame.FeedbackLink.ConfiguredUrl())) return;
            const float w = 280f, h = 88f;
            Button fb = Guild3D.PieceButton(topBar, "Btn_HeaderFeedback", Guild3D.Settings, "Header_Secondary_Grey", PopW - 80f - w, 40f, w, h, () => MyriadOfDragons.Metagame.FeedbackLink.OpenForm());
            Text ft = Guild3D.Label(fb.transform, "Text", StringTable.T("settings.feedback_top", "FEEDBACK"), 12f, 0f, w - 24f, h, 24, new Color(0.95f, 0.92f, 0.82f), true, TextAnchor.MiddleCenter);
            ft.resizeTextForBestFit = true; ft.resizeTextMinSize = 18; ft.resizeTextMaxSize = 24; ft.horizontalOverflow = HorizontalWrapMode.Overflow; ft.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>LOG OUT is the one destructive action: it keeps a clear gap from the settings actions beside it.</summary>
        private const float DestructiveGapPx = 72f;

        // CR-619: the Settings screen draws only Settings3DV1 / SettingsKit3DV1 pieces; the old SettingsKit toggle loader (SK / KitRoot) had no caller and is gone.

        private sealed class ToggleVisual { public Image Face; public Text Label; }
        private readonly System.Collections.Generic.Dictionary<Text, ToggleVisual> _toggleVisuals = new System.Collections.Generic.Dictionary<Text, ToggleVisual>();
        private readonly List<Image> _sectionNavHighlights = new List<Image>();
        private int _selectedSectionIndex;
        // WH-57: the section nav is real: each section owns the objects it built; the selected section is shown at the top of the content area, the others are hidden.
        private readonly List<string> _sectionLabels = new List<string>();
        private readonly List<float> _sectionTops = new List<float>();
        private static bool _remapContentX; // while the form is built, canvas x (48..1872) is mapped into the content area right of the rail (500..1872)
        private const float ContentLeft = 345f, ContentRight = 1460f, ContentFirstTop = 25f;
        // WH-66: UX73_Settings measured in 1920x1080 px. The sections stack in one centre column (x 340-1460); the rail is on the left (x 8-315), the profile card on the right (x 1490-1900).
        private const float HeaderW = 300f, HeaderH = 76f, ActionW = 190f, ActionH = 62f;
        private const float RailLabelLeft = 0.32f; // the baked medallion ends at ~0.26 of the plate; the text starts clear of it
        public const float RailLabelRightForTests = 0.86f; // the rail chevron starts at ~0.88 of the plate

        /// <summary>The Settings3DV1 toggle: the kit's Toggle_On piece when on, Toggle_Off when off (the piece carries the state; the hidden value text keeps ON / OFF for read-back).</summary>
        private void ApplyToggleVisual(Text valueText)
        {
            if (valueText == null || !_toggleVisuals.TryGetValue(valueText, out ToggleVisual v) || v.Face == null) return;
            bool on = valueText.text == "ON";
            v.Face.sprite = Guild3D.Get(Guild3D.Settings, on ? "Toggle_On" : "Toggle_Off");
            v.Face.color = Color.white;
            if (v.Label != null) v.Label.text = on ? StringTable.T("settings.on", "ON") : StringTable.T("settings.off", "OFF");
        }

        // CR-212: UX73 built region by region from the Settings3DV1 kit (all positions are the mock's 1920x1080 px): left rail with icons, seven stacked section cards (Panel_Section_*, 9-sliced),
        // real volume sliders, toggles with ON / OFF, language chips, the account card, help / legal links, About with REPLAY TUTORIAL, and the profile column.
        private const float CardX = 340f, CardW = 1118f;
        private static readonly Color Gold3 = new Color(0.96f, 0.80f, 0.42f);
        private static readonly Color Dim3 = new Color(0.80f, 0.78f, 0.70f);
        private static readonly Dictionary<string, Sprite> _derivedSprites = new Dictionary<string, Sprite>();

        private static Sprite Sliced(string piece, float l, float t, float r, float b)
        {
            string key = piece + "|sliced|" + l + "|" + t;
            if (_derivedSprites.TryGetValue(key, out Sprite s) && s != null) return s;
            Sprite src = Guild3D.Get(Guild3D.Settings, piece);
            if (src == null) return null;
            s = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(l, b, r, t));
            _derivedSprites[key] = s;
            return s;
        }

        private static Sprite SettingsFrame()
        {
            const string key = "SettingsKit3DV1|SET_Frame";
            if (_derivedSprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Sprite source = Resources.Load<Sprite>("UI/SettingsKit3DV1/SET_Frame");
            if (source == null) return null;
            Sprite frame = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(120f, 100f, 120f, 100f));
            _derivedSprites[key] = frame;
            return frame;
        }

        /// <summary>CR-624: the kit row plate (Settings3DV1 Rail_Row_Normal, 758 x 192: dragon medallion at the left, pointed end at the right) as a 3-slice, so a 1040 x 64 row keeps its medallion and ends at their own ratio instead of being stretched 4x: left border 197 px, right 90 px, no vertical border, drawn at pixelsPerUnitMultiplier = 192 / row height.</summary>
        private static Sprite RowSprite()
        {
            const string key = "Settings3DV1|RowPlate3Slice";
            if (_derivedSprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Sprite src = Guild3D.Get(Guild3D.Settings, "Rail_Row_Normal");
            if (src == null) return null;
            Sprite s = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(197f, 0f, 90f, 0f));
            _derivedSprites[key] = s;
            return s;
        }

        private static void StyleRow(Image im, float rowH)
        {
            Sprite s = RowSprite(); if (im == null || s == null) return;
            im.sprite = s; im.type = Image.Type.Sliced; im.preserveAspect = false; im.color = Color.white; im.pixelsPerUnitMultiplier = Mathf.Max(1f, s.rect.height / Mathf.Max(1f, rowH));
        }

        /// <summary>CR-625: a label on a row-plate button: it starts after the plate's medallion (72 px), keeps 24 px at the right, one line, best-fit 18 and up.</summary>
        private static void RowText(Text t, int max = 24)
        {
            if (t == null) return;
            RectTransform r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(72f, 4f); r.offsetMax = new Vector2(-24f, -4f);
            t.alignment = TextAnchor.MiddleCenter; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = max; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static Image RowPlate(Transform p, string name, float y)
        {
            Image plate = Guild3D.Piece(p, name, Guild3D.Settings, "Rail_Row_Normal", ColX, y, ColW, RowH, false);
            StyleRow(plate, RowH); plate.raycastTarget = false; plate.transform.SetAsFirstSibling();
            return plate;
        }

        private static Sprite Crop(string piece, float x0, float x1)
        {
            string key = piece + "|crop|" + x0 + "|" + x1;
            if (_derivedSprites.TryGetValue(key, out Sprite s) && s != null) return s;
            Sprite src = Guild3D.Get(Guild3D.Settings, piece);
            if (src == null) return null;
            Rect r = src.rect;
            s = Sprite.Create(src.texture, new Rect(r.x + x0 * r.width, r.y, (x1 - x0) * r.width, r.height), new Vector2(0.5f, 0.5f), 100f);
            _derivedSprites[key] = s;
            return s;
        }

        private static Sprite CircleMask()
        {
            if (_derivedSprites.TryGetValue("circle", out Sprite s) && s != null) return s;
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = x - (n - 1) / 2f, dy = y - (n - 1) / 2f;
                px[y * n + x] = dx * dx + dy * dy <= (n / 2f) * (n / 2f) ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
            tex.SetPixels32(px); tex.Apply(false, false);
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            _derivedSprites["circle"] = s;
            return s;
        }

        private Image Card(Transform p, string name, string piece, float y, float h)
        {
            Image im = Guild3D.Piece(p, name, Guild3D.Settings, piece, CardX, y, CardW, h);
            im.sprite = Sliced(piece, 62f, 40f, 62f, 40f); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 2f;
            return im;
        }

        private static Image Icon(Transform p, string name, string piece, float x, float y, float size)
        {
            Image im = Guild3D.Piece(p, name, Guild3D.Settings, piece, x, y, size, size);
            im.preserveAspect = true;
            return im;
        }

        private static Text Txt(Transform p, string name, string text, float x, float y, float w, float h, int size, Color col, bool bold, TextAnchor a = TextAnchor.MiddleLeft)
            => Guild3D.Label(p, name, text, x, y, w, h, size, col, bold, a);

        private void CardTitle(Transform p, string piece, string title, float y)
        {
            Icon(p, "Icon_" + title, piece, CardX + 36f, y + 12f, 50f);
            Txt(p, "Title_" + title, title, CardX + 108f, y + 4f, 540f, 26f, 24, Gold3, true);
        }

        private GameObject RowContainer(Transform body, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(body, false);
            SetPx(go.GetComponent<RectTransform>(), 0f, 0f, 1920f, 1080f);
            return go;
        }

        private Text ToggleRow(Transform row, string rowName, float x, float y, string onOffName, out Text valueText)
        {
            valueText = UISharedFoundation.CreateText(row, "Value", "", UITextRole.Body, TextAnchor.MiddleLeft, Dim3, true, new Vector2(60f, 30f));
            valueText.raycastTarget = false; valueText.enabled = false;
            x = 1410f;      // CR-1286: the ON / OFF label stood on the plate end ornament (x 1590+): the toggle is 30 px further left; CR-624: toggle 117 + label 60 end at 1625, inside the row plate (right edge 1640)
            Button toggleBtn = Guild3D.PieceButton(row, "Btn_Toggle", Guild3D.Settings, "Toggle_On", x, y - 8f, 117f, 56f, () => onToggleFor(rowName)); UiHitArea.Ensure(toggleBtn); TouchTarget.Expand(toggleBtn);      // Toggle_On is 299 x 143 (2.09:1): 117 x 56, no stretch
            UiHitArea toggleHit = toggleBtn.GetComponent<UiHitArea>(); if (toggleHit != null) { toggleHit.Min = Mathf.Min(TouchTarget.MinForDevice, ToggleSectionPitch(Application.isMobilePlatform, Screen.height, Screen.dpi) - 4f); toggleHit.Apply(); }      // Keep adjacent toggle rows distinct while reaching the device floor.
            toggleBtn.GetComponent<Image>().preserveAspect = true;
            Text onOff = Txt(row, onOffName, "ON", x + 124f, y - 8f, 60f, 56f, 20, Ivory3, true);
            _toggleVisuals[valueText] = new ToggleVisual { Face = toggleBtn.GetComponent<Image>(), Label = onOff };
            return onOff;
        }

        private static readonly Color Ivory3 = new Color(0.96f, 0.92f, 0.82f);

        private Slider BuildSlider(Transform parent, string name, float x, float y, float w, float h, float initial, Action<float> onChange)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            float cap = h * 0.53f, knob = h * 0.95f;
            Image bg = NewImg(go.transform, "Track", Crop("Slider_Track_With_Knob", 0.62f, 0.90f), 0f, 0f, 1f, 1f);
            NewImg(go.transform, "CapL", Crop("Slider_Track_With_Knob", 0f, 0.07f), 0f, 0f, 0f, 1f).rectTransform.sizeDelta = new Vector2(cap, 0f);
            Image capR = NewImg(go.transform, "CapR", Crop("Slider_Track_With_Knob", 0.93f, 1f), 1f, 0f, 1f, 1f); capR.rectTransform.pivot = new Vector2(1f, 0.5f); capR.rectTransform.sizeDelta = new Vector2(cap, 0f);
            RectTransform fa = new GameObject("FillArea", typeof(RectTransform)).GetComponent<RectTransform>();
            fa.SetParent(go.transform, false); fa.anchorMin = Vector2.zero; fa.anchorMax = Vector2.one; fa.offsetMin = new Vector2(cap * 0.7f, h * 0.22f); fa.offsetMax = new Vector2(-cap * 0.7f, -h * 0.22f);
            Image fill = NewImg(fa, "Fill", Crop("Slider_Track_With_Knob", 0.10f, 0.40f), 0f, 0f, 0f, 1f); fill.raycastTarget = false;
            RectTransform ha = new GameObject("HandleArea", typeof(RectTransform)).GetComponent<RectTransform>();
            ha.SetParent(go.transform, false); ha.anchorMin = Vector2.zero; ha.anchorMax = Vector2.one; ha.offsetMin = new Vector2(knob * 0.5f, 0f); ha.offsetMax = new Vector2(-knob * 0.5f, 0f);
            Image handle = NewImg(ha, "Handle", Crop("Slider_Track_With_Knob", 0.44f, 0.565f), 0f, 0f, 0f, 1f); handle.rectTransform.sizeDelta = new Vector2(knob, 0f); handle.raycastTarget = true;      // the knob is the slider's target graphic: it takes the drag
            Slider s = go.GetComponent<Slider>();
            Image hit = go.GetComponent<Image>(); if (hit == null) hit = go.AddComponent<Image>(); hit.color = Color.clear; hit.raycastTarget = true;      // the whole slider is the hit surface (the drawing and the hitbox are one object)
            s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = hit; s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f; s.maxValue = 1f; s.wholeNumbers = false; s.SetValueWithoutNotify(initial);
            s.onValueChanged.AddListener(v => onChange?.Invoke(v));
            bg.raycastTarget = true;
            return s;
        }

        private static Image NewImg(Transform parent, string name, Sprite sp, float ax0, float ay0, float ax1, float ay1)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image));
            g.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)g.transform; r.anchorMin = new Vector2(ax0, ay0); r.anchorMax = new Vector2(ax1, ay1); r.offsetMin = r.offsetMax = Vector2.zero;
            Image im = g.GetComponent<Image>(); im.sprite = sp; im.raycastTarget = false; im.preserveAspect = false;
            return im;
        }

        private Text _musicPct, _effectsPct, _hapticsValueText;

        // ---- MT-69: Settings is a two-column popup over the live scene. Left: six sections (icon + label). Right: the selected section as a plain list of rows (label left, control right, 28 px text, 12 px grid), no section frames.
        private const float PopX = 47.5f, PopY = 41.5f, PopW = 1825f, PopH = 997f;
        private const float RailX = 292f, RailY = 180f, RailW = 260f, RailH = 64f, RailPitch = 72f;      // compact rows stay clear of the shared Back rect
        /// <summary>CR-622: the six empty rail plates are BAKED into SET_Frame (measured on the 1920 x 1080 canvas: x 85..458, the plates 1 and 6 are 94 high, the four between 124-128). The nav rows stand exactly on them.</summary>
        private static readonly Rect[] RailPlates =
        {
            // R4: re-measured on the current SET_Frame (owner view): the six baked plates are centred at y 166 / 305 / 462 / 620 / 777 / 921; the old rows stood between plates and left the last two plates empty
            new Rect(85f, 134f, 373f, 64f), new Rect(85f, 273f, 373f, 64f), new Rect(85f, 430f, 373f, 64f),
            new Rect(85f, 588f, 373f, 64f), new Rect(85f, 745f, 373f, 64f), new Rect(85f, 889f, 373f, 64f),
        };
        // Keep the first content row visibly clear of SET_Frame's inner top edge (PopY + 96).
        private const float ColX = 600f, ColW = 1040f, RowH = 64f, RowPitch = 76f, Row0 = 304f;
        public static float FirstContentRowTopForTests => Row0;
        public static float FrameInnerTopForTests => PopY + 96f;
        public static float ContentRowHeightForTests => RowH;
        public static float ContentRowPitchForTests => RowPitch;

        public static bool RowsDoNotOverlapForTests(float firstTop, float firstHeight, float secondTop, float secondHeight) =>
            firstTop + firstHeight <= secondTop || secondTop + secondHeight <= firstTop;
        private readonly List<List<GameObject>> _sectionObjects = new List<List<GameObject>>();
        private readonly List<string> _languageCodes = new List<string>();
        private Text _chatLanguageLabel;

        public static string[] SectionNames => new[] { StringTable.T("settings.nav.audio", "AUDIO"), StringTable.T("settings.nav.display", "DISPLAY"), StringTable.T("settings.nav.notifications", "NOTIFICATIONS"), StringTable.T("settings.nav.language", "LANGUAGE"), StringTable.T("settings.nav.account", "ACCOUNT"), StringTable.T("settings.nav.help", "HELP") };

        private GameObject Section(Transform body, string name, int section)
        {
            GameObject go = RowContainer(body, name);
            while (_sectionObjects.Count <= section) _sectionObjects.Add(new List<GameObject>());
            _sectionObjects[section].Add(go);
            return go;
        }

        private static float RowY(int row) => Row0 + row * RowPitch;
        public static float ToggleSectionPitch(bool mobile, float screenHeightPx, float dpi) => TouchTarget.MinForScreen(mobile, screenHeightPx, dpi) > TouchTarget.Min ? 130f : RowPitch;
        private static float ToggleRowY(int row, bool mobile, float screenHeightPx, float dpi) => Row0 + row * ToggleSectionPitch(mobile, screenHeightPx, dpi);

        /// <summary>CR-619 (P619): a one-line grey subtitle (18 px, the skin's small-text floor) under a row label: the label keeps the top 38 px of the 64 px row, the hint the next 24.</summary>
        private static void RowHint(Transform p, Text label, float y, string key, string english, float w)
        {
            label.rectTransform.sizeDelta = new Vector2(label.rectTransform.sizeDelta.x, 38f);
            // CR-792 (P792): the hints were NEVER drawn: the rect was 24 px tall with vertical Truncate, and the Cinzel line at 18 px is about 27 px tall, so a Truncate text does not draw a line that does not fit its rect (the whole
            // line vanished). Now: 30 px tall, vertical Overflow (a single line never needs the height), light grey (0.80 / 0.78 / 0.70 on the dark panel is above 10:1) and a dark shadow so it also reads over the plate art
            Text hint = Txt(p, label.name + "Hint", StringTable.T(key, english), ColX + 82f, y + 34f, w - 10f, 30f, 18, Dim3, false);
            hint.horizontalOverflow = HorizontalWrapMode.Overflow; hint.verticalOverflow = VerticalWrapMode.Overflow; hint.raycastTarget = false;
            var hintShadow = hint.gameObject.AddComponent<Shadow>(); hintShadow.effectColor = new Color(0f, 0f, 0f, 0.9f); hintShadow.effectDistance = new Vector2(1.5f, -1.5f);
            hint.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 18;
        }

        private static Text RowLabel(Transform p, string name, string text, float y, float w = 560f)
        {
            RowPlate(p, name + "_Plate", y);      // CR-624: every row stands on the kit plate; the label starts after its medallion (66 px) and stays inside it
            Text label = Txt(p, name, text, ColX + 82f, y, Mathf.Max(120f, w - 82f), RowH, 28, Ivory3, false);      // CR-674 (P674): 10 px more left inset (it touched the medallion cap)
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 18; label.resizeTextMaxSize = 28;
            label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        private void BuildForm()
        {
            GameObject panel = new GameObject("SettingsBody", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_canvasObj.transform, false);
            Image panelBg = panel.GetComponent<Image>();
            panelBg.raycastTarget = false; panelBg.color = Color.clear;
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero; panelRect.anchorMax = Vector2.one; panelRect.offsetMin = Vector2.zero; panelRect.offsetMax = Vector2.zero;
            Transform body = panel.transform;
            _sectionObjects.Clear(); _sectionLabels.Clear(); _sectionTops.Clear();

            // the dimmed scene behind (it takes the taps, so nothing under the popup is pressed) and the popup plate
            Image dim = new GameObject("Dim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dim.transform.SetParent(body, false);
            SetPx(dim.rectTransform, 0f, 0f, 1920f, 1080f);
            dim.color = new Color(0f, 0f, 0f, 0.62f); dim.raycastTarget = true;
            Image pop = Guild3D.Piece(body, "Popup", Guild3D.Settings, "Rail_Row_Normal", PopX, PopY, PopW, PopH, true);
            pop.sprite = SettingsFrame();
            pop.type = Image.Type.Sliced; pop.preserveAspect = false; pop.color = Color.white;
            Image rule = Guild3D.Piece(body, "RailRule", Guild3D.Settings, "Rail_Row_Normal", RailX + RailW + 18f, RailY, 2f, 6f * RailPitch);
            rule.sprite = null; rule.color = new Color(0.96f, 0.80f, 0.42f, 0.35f);      rule.gameObject.SetActive(false);      // CR-622: the frame carries its own divider; this hairline floated at x 570

            PlayerProfile profile = SaveManager.SaveData;
            string playerName = MyriadOfDragons.UI.MetagameShellProfileBinding.DisplayNameFor(profile != null ? profile.PlayerName : null);

            // ---- 0 AUDIO: Music and Effects sliders with a real percent (AudioLevels, PlayerPrefs) and the master Sound switch ----
            GameObject audio = Section(body, "AudioRow", 0);
            bool mobile = Application.isMobilePlatform; float screenHeight = Screen.height, dpi = Screen.dpi;
            RowHint(audio.transform, RowLabel(audio.transform, "MusicLabel", StringTable.T("settings.music", "Music"), ToggleRowY(0, mobile, screenHeight, dpi), 200f), ToggleRowY(0, mobile, screenHeight, dpi), "settings.music_hint", "Background music", 168f);
            BuildSlider(audio.transform, "MusicSlider", 884f, ToggleRowY(0, mobile, screenHeight, dpi) + 4f, 576f, 56f, AudioLevels.Music, v => { AudioLevels.SetMusic(v); _musicPct.text = Mathf.RoundToInt(v * 100f) + "%"; });
            _musicPct = Txt(audio.transform, "MusicPct", Mathf.RoundToInt(AudioLevels.Music * 100f) + "%", 1470f, ToggleRowY(0, mobile, screenHeight, dpi), 110f, RowH, 28, Ivory3, false, TextAnchor.MiddleRight);
            RowHint(audio.transform, RowLabel(audio.transform, "EffectsLabel", StringTable.T("settings.effects", "Effects"), ToggleRowY(1, mobile, screenHeight, dpi), 200f), ToggleRowY(1, mobile, screenHeight, dpi), "settings.effects_hint", "Hits and spells", 168f);
            BuildSlider(audio.transform, "EffectsSlider", 884f, ToggleRowY(1, mobile, screenHeight, dpi) + 4f, 576f, 56f, AudioLevels.Effects, v => { AudioLevels.SetEffects(v); _effectsPct.text = Mathf.RoundToInt(v * 100f) + "%"; });
            _effectsPct = Txt(audio.transform, "EffectsPct", Mathf.RoundToInt(AudioLevels.Effects * 100f) + "%", 1470f, ToggleRowY(1, mobile, screenHeight, dpi), 110f, RowH, 28, Ivory3, false, TextAnchor.MiddleRight);
            RowHint(audio.transform, RowLabel(audio.transform, "SoundLabel", StringTable.T("settings.sound", "Sound"), ToggleRowY(2, mobile, screenHeight, dpi), 400f), ToggleRowY(2, mobile, screenHeight, dpi), "settings.sound_hint", "Master switch for all game audio", 700f);
            ToggleRow(audio.transform, "AudioRow", 1500f, ToggleRowY(2, mobile, screenHeight, dpi) + 12f, "OnOff", out _audioValueText);
            Txt(audio.transform, "VersionLine", StringTable.F("settings.version", "Version {0}", Application.version), ColX, ToggleRowY(4, mobile, screenHeight, dpi), 900f, RowH, 22, Dim3, false);
            _sectionLabels.Add(SectionNames[0]); _sectionTops.Add(RowY(0));

            // ---- 1 DISPLAY ----
            GameObject disp = Section(body, "ReducedMotionRow", 1);
            RowLabel(disp.transform, "Caption", StringTable.T("settings.reduced_motion", "Reduced Motion"), ToggleRowY(0, mobile, screenHeight, dpi), 760f);
            ToggleRow(disp.transform, "ReducedMotionRow", 1500f, ToggleRowY(0, mobile, screenHeight, dpi) + 12f, "OnOff", out _reduceMotionValueText);
            // CR-646 (FR-437): "Skip spell cinematics", a device flag in PlayerPrefs under exactly "skipSpellCinematics" (default off); the spell cast code reads AudioLevels.SkipSpellCinematics
            RowLabel(disp.transform, "SkipSpellCaption", StringTable.T("settings.skip_spell_cinematics", "Skip spell cinematics"), ToggleRowY(1, mobile, screenHeight, dpi), 760f);
            ToggleRow(disp.transform, "SkipSpellRow", 1500f, ToggleRowY(1, mobile, screenHeight, dpi) + 12f, "OnOff", out _skipSpellValueText);
            Text skipHint = Txt(disp.transform, "SkipSpellHint", StringTable.T("settings.skip_spell_cinematics_hint", "Plays only a short flash when a spell is cast."), ColX + 72f, ToggleRowY(1, mobile, screenHeight, dpi) + RowH + 4f, 900f, 32f, 20, Dim3, false);
            skipHint.resizeTextForBestFit = true; skipHint.resizeTextMinSize = 18; skipHint.resizeTextMaxSize = 20; skipHint.horizontalOverflow = HorizontalWrapMode.Wrap; skipHint.verticalOverflow = VerticalWrapMode.Truncate;
            // CR-864 (P864): TEXT SIZE: Normal / Large (115 percent) / Largest (130 percent), a device flag (PlayerPrefs "textSizeStep"), independent of Reduced Motion; the kit screens follow within a quarter second
            RowLabel(disp.transform, "TextSizeCaption", StringTable.T("settings.text_size", "Text size"), ToggleRowY(2, mobile, screenHeight, dpi) + 44f, 400f);
            _textSizeImages.Clear(); _textSizeLabels.Clear();
            {
                string[] tsNames = { StringTable.T("settings.text_size_normal", "Normal"), StringTable.T("settings.text_size_large", "Large"), StringTable.T("settings.text_size_largest", "Largest") };
                const float tsW = 200f, tsH = 56f, tsGap = 12f; float tsX0 = ColX + ColW - (3f * tsW + 2f * tsGap);
                for (int ti = 0; ti < 3; ti++)
                {
                    Image tsChip = Guild3D.Piece(disp.transform, "Btn_TextSize_" + ti, Guild3D.Settings, "Header_Secondary_Grey", tsX0 + ti * (tsW + tsGap), ToggleRowY(2, mobile, screenHeight, dpi) + 46f, tsW, tsH, true);
                    Text tsText = Guild3D.Field(tsChip, Guild3D.Settings, "Header_Secondary_Grey", "title", tsNames[ti], 24, Dim3, false, TextAnchor.MiddleCenter, "Text");
                    tsText.resizeTextForBestFit = true; tsText.resizeTextMinSize = 22; tsText.resizeTextMaxSize = 24; tsText.horizontalOverflow = HorizontalWrapMode.Overflow; tsText.verticalOverflow = VerticalWrapMode.Overflow;
                    Button tsBtn = tsChip.gameObject.AddComponent<Button>(); tsBtn.targetGraphic = tsChip; tsBtn.transition = Selectable.Transition.None; TouchTarget.Expand(tsChip);
                    int stepCaptured = ti;
                    tsBtn.onClick.AddListener(() => { TextSizeStep.Set(stepCaptured); RefreshTextSizeChips(); });
                    _textSizeImages.Add(tsChip); _textSizeLabels.Add(tsText);
                }
                RefreshTextSizeChips();
            }
            _sectionLabels.Add(SectionNames[1]); _sectionTops.Add(RowY(0));

            // ---- 2 NOTIFICATIONS ----
            GameObject notif = Section(body, "NotificationsRow", 2);
            RowLabel(notif.transform, "Caption", StringTable.T("settings.notifications_ingame", "In-Game Notifications"), ToggleRowY(0, mobile, screenHeight, dpi), 620f);
            ToggleRow(notif.transform, "NotificationsRow", 1500f, ToggleRowY(0, mobile, screenHeight, dpi) + 12f, "OnOff", out _notificationsValueText);
            GameObject hap = Section(body, "HapticsRow", 2);
            RowHint(hap.transform, RowLabel(hap.transform, "Caption", StringTable.T("settings.haptics", "Haptics"), ToggleRowY(1, mobile, screenHeight, dpi) + 12f, 760f), ToggleRowY(1, mobile, screenHeight, dpi) + 12f, "settings.haptics_hint", "Vibration on hits and taps", 700f);
            ToggleRow(hap.transform, "HapticsRow", 1500f, ToggleRowY(1, mobile, screenHeight, dpi) + 12f, "OnOff", out _hapticsValueText);
            _sectionLabels.Add(SectionNames[2]); _sectionTops.Add(RowY(0));

            // ---- 3 LANGUAGE: every language with a table as a chip, 4 to a row; a language whose table is not ready is not in the list at all ----
            GameObject lang = Section(body, "LanguageRow", 3);
            RowLabel(lang.transform, "Caption", StringTable.T("settings.section.language", "Language"), RowY(0), 600f);
            _languageOptionButtons.Clear(); _languageOptionLabels.Clear(); _languageOptionImages.Clear(); _languageCodes.Clear();
            // StringTable.Choices already applies offered_languages, table availability and readiness.
            string[][] choices = StringTable.Choices;
            const int cols = 3; const float chipW = 210f, chipH = 56f, gap = 4f, capH = 22f;      // P2690: a language's "beta translation" caption stands UNDER its chip (it was a second line inside a one-line chip), so each row is chipH + capH + gap      // three offered chips at 222 px pitch
            for (int i = 0; i < choices.Length; i++)
            {
                string code = choices[i][0];
                string chipText = code == "pt-BR" ? "Português" : code == "es-419" ? "Español" : choices[i][1];      // CR-494: the native name as listed in StringTable.Choices (English, Bahasa Melayu, Bahasa Indonesia)
                string betaCaption = choices[i].Length > 2 && !string.IsNullOrEmpty(choices[i][2]) ? "(" + choices[i][2] + ")" : null;
                bool selected = string.Equals(StringTable.Current, code, StringComparison.OrdinalIgnoreCase);
                float cx = ColX + (i % cols) * (chipW + 12f), cy = RowY(1) + (i / cols) * (chipH + capH + gap);
                Image chip = Guild3D.Piece(lang.transform, "Btn_Language_" + i, Guild3D.Settings, selected ? "Header_Primary" : "Header_Secondary_Grey", cx, cy, chipW, chipH, true);
                chip.color = Color.white;
                Text ct = Guild3D.Field(chip, Guild3D.Settings, selected ? "Header_Primary" : "Header_Secondary_Grey", "title", chipText, 24, selected ? Gold3 : Dim3, selected, TextAnchor.MiddleCenter, "Text");
                if (code == "zh-Hans")
                {
                    Font simplifiedChineseFont = Resources.Load<Font>("Fonts/NotoSansSC-Regular");
                    if (simplifiedChineseFont != null) ct.font = simplifiedChineseFont;
                }
                ct.resizeTextForBestFit = true; ct.resizeTextMinSize = 22; ct.resizeTextMaxSize = 24; ct.horizontalOverflow = HorizontalWrapMode.Overflow; ct.verticalOverflow = VerticalWrapMode.Overflow;
                Button ob = chip.gameObject.AddComponent<Button>(); ob.targetGraphic = chip; ob.transition = Selectable.Transition.None; TouchTarget.Expand(chip);      // CR-522
                string captured = code;
                ob.onClick.AddListener(() => SelectLanguage(captured));
                _languageOptionButtons.Add(ob); _languageOptionLabels.Add(ct); _languageOptionImages.Add(chip); _languageCodes.Add(code);
                if (betaCaption != null)
                {
                    Text cap = Txt(lang.transform, "BetaCaption_" + i, betaCaption.ToUpperInvariant(), cx, cy + chipH + 2f, chipW, capH - 2f, 18, Dim3, false);
                    cap.alignment = TextAnchor.UpperCenter; cap.horizontalOverflow = HorizontalWrapMode.Overflow; cap.verticalOverflow = VerticalWrapMode.Overflow; cap.raycastTarget = false;
                }
            }
            int chipRows = Mathf.Max(2, (choices.Length + cols - 1) / cols);      // MT-108: 11 languages need three rows of four
            float languageHintY = RowY(1) + chipRows * (chipH + capH + gap) - gap + 4f;
            Txt(lang.transform, "ClosedTestLanguageHint", StringTable.T("closedtest.language_hint", "Language: Settings > Language"), ColX, languageHintY, ColW, 28f, 20, Dim3, false);
            if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Chat))      // MT-143: no Chat language row while Chat is off
            {
                float chatY = RowY(1) + chipRows * (chipH + capH + gap) + 24f;
                RowLabel(lang.transform, "ChatLanguageCaption", StringTable.T("settings.chat_language", "Chat language"), chatY, 560f);
                Image chatChip = Guild3D.Piece(lang.transform, "Btn_ChatLanguage", Guild3D.Settings, "Rail_Row_Normal", ColX + ColW - 420f, chatY + 2f, 420f, 56f, true);
                StyleRow(chatChip, 56f);      // CR-625: the kit row 3-slice (no stretch)
                _chatLanguageLabel = Guild3D.Field(chatChip, Guild3D.Settings, "Header_Secondary_Grey", "title", ChatLanguagePref.DisplayName(), 24, Ivory3, true, TextAnchor.MiddleCenter, "Text"); RowText(_chatLanguageLabel);
                _chatLanguageLabel.resizeTextMinSize = 22; _chatLanguageLabel.horizontalOverflow = HorizontalWrapMode.Overflow; _chatLanguageLabel.verticalOverflow = VerticalWrapMode.Overflow;
                Button chatBtn = chatChip.gameObject.AddComponent<Button>(); chatBtn.targetGraphic = chatChip; chatBtn.transition = Selectable.Transition.None; TouchTarget.Expand(chatChip);
                chatBtn.onClick.AddListener(() => { ChatLanguagePref.Cycle(); if (_chatLanguageLabel != null) _chatLanguageLabel.text = ChatLanguagePref.DisplayName(); });
                Txt(lang.transform, "ChatLanguageSub", StringTable.T("settings.chat_language_sub", "Tap to change. Messages are shown in this language where a translation exists."), ColX, chatY + 52f, ColW, 32f, 22, Dim3, false);
            }
            _languageValueText = UISharedFoundation.CreateText(lang.transform, "Value", "", UITextRole.Body, TextAnchor.MiddleLeft, Dim3, true, new Vector2(60f, 30f)); _languageValueText.enabled = false; _languageValueText.raycastTarget = false;
            _sectionLabels.Add(SectionNames[3]); _sectionTops.Add(RowY(0));

            // ---- 4 ACCOUNT ----
            GameObject acct = Section(body, "LogoutRow", 4);
            BuildPortraitRing(acct.transform, "AcctPortrait", ColX, RowY(0) + 2f, 64f);
            Txt(acct.transform, "AcctName", playerName, ColX + 96f, RowY(0), 420f, 36f, 28, Ivory3, false);
            bool demo = MyriadOfDragons.Metagame.ReviewBuild.IsOn;      // the review build shows the demo account (linked); a real build is a guest
            Text accountEmail = Txt(acct.transform, "AcctEmail", StringTable.T("settings.guest", "Guest"), ColX + 96f, RowY(0) + 36f, 420f, 30f, 22, Dim3, false);
            accountEmail.horizontalOverflow = HorizontalWrapMode.Overflow; accountEmail.verticalOverflow = VerticalWrapMode.Overflow;
            Image pill = Guild3D.Piece(acct.transform, "LinkedPill", Guild3D.Settings, "Pill_Linked", ColX + ColW - 220f, RowY(0) - 4f, 220f, 70f);      // CR-625: Pill_Linked is 452 x 144 (3.14:1): 220 x 70
            // LOGIN-3: a guest sees LINK ACCOUNT (tappable) only when a provider is configured AND integrated; otherwise the plain GUEST pill as before.
            bool linkedReal = !demo && AccountLinkPrompt.IsAlreadyLinked();
            bool linkable = !demo && !linkedReal && LoginFlow.AccountsAllowed && LoginProviderConfig.Offered().Count > 0;
            Guild3D.Field(pill, Guild3D.Settings, "Pill_Linked", "label", linkable ? StringTable.T("settings.pill_link", "LINK ACCOUNT") : (demo || linkedReal) ? StringTable.T("settings.pill_linked", "LINKED") : StringTable.T("settings.pill_guest", "GUEST"), 22, Ivory3, true, TextAnchor.MiddleCenter, "Label");
            if (linkable || linkedReal)      // a linked player taps the pill to reach the linked accounts and UNLINK
            {
                pill.raycastTarget = true;
                Button pillBtn = pill.gameObject.AddComponent<Button>(); TouchTarget.Expand(pill);
                pillBtn.targetGraphic = pill;
                pillBtn.onClick.AddListener(() => AccountLinkPrompt.Show(gameObject, null));
                UiHitArea.Ensure(pillBtn);
            }
            int acctRow = 1;
            if (CloudSaveServices.Available)      // MT-17: "Cloud save: Last synced 3 min ago", tap to open SYNC NOW
            {
                CloudSaveServices.EnsureRunner();
                RowLabel(acct.transform, "CloudSaveCaption", StringTable.T("settings.cloud_save", "Cloud save"), RowY(acctRow), 300f);
                Text cloud = Txt(acct.transform, "CloudSaveStatus", CloudSaveCopy.LastSynced(CloudSaveServices.Service.LastSyncedUtc, System.DateTime.UtcNow), ColX + 300f, RowY(acctRow), ColW - 300f, RowH, 24, Dim3, false, TextAnchor.MiddleRight);
                cloud.resizeTextForBestFit = true; cloud.resizeTextMinSize = 22; cloud.resizeTextMaxSize = 24; cloud.horizontalOverflow = HorizontalWrapMode.Overflow; cloud.verticalOverflow = VerticalWrapMode.Overflow;
                cloud.raycastTarget = true;
                Button cloudBtn = cloud.gameObject.AddComponent<Button>(); cloudBtn.targetGraphic = cloud; TouchTarget.Expand(cloud);
                cloudBtn.onClick.AddListener(() => CloudSavePresenter.Show(gameObject, CloudSaveServices.Service, null));
                UiHitArea.Ensure(cloudBtn);
                acctRow++;
            }
            int toolRow = acctRow + 1;
            if (MyriadOfDragons.Purchasing.PurchaseServices.StoreAvailable)      // MT-85: RESTORE PURCHASES replays the store's earlier purchases through the same server check; only offered where a store exists
            {
                _restoreRow = toolRow;
                Button restore = Guild3D.PieceButton(acct.transform, "Btn_RestorePurchases", Guild3D.Settings, "Rail_Row_Normal", ColX, RowY(toolRow) + 6f, 380f, 58f, () => _ = RestorePurchasesAsync());
                StyleRow(restore.GetComponent<Image>(), 58f);
                RowText(Guild3D.Field(restore.GetComponent<Image>(), Guild3D.Settings, "Header_Secondary_Grey", "title", StringTable.T("settings.restore_purchases", "RESTORE PURCHASES"), 22, Ivory3, true, TextAnchor.MiddleCenter, "Text"), 22);
                toolRow++;
            }
            if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Safety))      // MT-86: the block list, where block exists
            {
                Button blocked = Guild3D.PieceButton(acct.transform, "Btn_BlockedPlayers", Guild3D.Settings, "Rail_Row_Normal", ColX, RowY(toolRow) + 6f, 380f, 58f, () => { if (_blockedPopup == null) _blockedPopup = BlockedPlayersPopup.Build(_canvasObj.transform, () => _blockedPopup = null); });
                StyleRow(blocked.GetComponent<Image>(), 58f);
                RowText(Guild3D.Field(blocked.GetComponent<Image>(), Guild3D.Settings, "Header_Secondary_Grey", "title", StringTable.T("settings.blocked_players", "BLOCKED PLAYERS"), 22, Ivory3, true, TextAnchor.MiddleCenter, "Text"), 22);
            }
            Button logout = Guild3D.PieceButton(acct.transform, "Btn_Logout", Guild3D.Settings, "Rail_Row_Normal", ColX, RowY(acctRow) + 6f, 280f, 58f, OnLogout);
            StyleRow(logout.GetComponent<Image>(), 58f);
            RowText(Guild3D.Field(logout.GetComponent<Image>(), Guild3D.Settings, "Header_Secondary_Grey", "title", StringTable.T("settings.log_out", "LOG OUT"), 24, Ivory3, true, TextAnchor.MiddleCenter, "Text"));
            if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Account))      // MT-143 (CC13): no accounts in the closed test, so no DELETE ACCOUNT row while the Account module is off
            {
                Button delBtn = Guild3D.PieceButton(acct.transform, "Btn_DeleteAccount", Guild3D.Settings, "Button_DeleteAccount_Normal", ColX + ColW - 380f, RowY(acctRow) + 4f, 380f, 64f, OnDeleteAccount);
                StyleRow(delBtn.GetComponent<Image>(), 64f); delBtn.GetComponent<Image>().color = new Color(1f, 0.62f, 0.58f, 1f);      // CR-625: the kit row 3-slice tinted red (the 335 x 146 delete art is 2.3:1: 380 x 64 stretched it 2.6x)
                // the plate's icon sits in the middle: DELETE to its left, ACCOUNT to its right, both inside the button
                Text delLabel = Guild3D.Label(delBtn.transform, "Text", StringTable.T("settings.delete_account", "DELETE ACCOUNT"), 0f, 0f, 10f, 10f, 20, Ivory3, true, TextAnchor.MiddleLeft);
                RowText(delLabel, 20);
                delLabel.resizeTextForBestFit = true; delLabel.resizeTextMinSize = 18; delLabel.resizeTextMaxSize = 20; delLabel.horizontalOverflow = HorizontalWrapMode.Overflow; delLabel.verticalOverflow = VerticalWrapMode.Overflow;
            }
            _sectionLabels.Add(SectionNames[4]); _sectionTops.Add(RowY(0));

            // ---- 5 HELP: links as plain rows, the version, REPLAY TUTORIAL ----
            GameObject help = Section(body, "HelpRow", 5);
            string[] helpLabel = { StringTable.T("settings.help_center", "HELP CENTER"), StringTable.T("settings.terms", "TERMS OF SERVICE"), StringTable.T("settings.privacy", "PRIVACY POLICY") }, helpIcon = { "Icon_Help_Question", "Icon_Help_Document", "Icon_Help_Shield" };
            string[] helpKey = { "help", "terms", "privacy" };
            int helpRow = 0;
            for (int i = 0; i < 3; i++)
            {
                string key = helpKey[i];
                if (!MyriadOfDragons.Metagame.ReviewBuild.IsOn && (key == "terms" || key == "privacy") && !SettingsLinks.HasHelpLink(key)) continue;      // an empty link hides the row, never a dead button
                Button hb = Guild3D.PieceButton(help.transform, "Btn_Link_" + i, Guild3D.Settings, "Rail_Row_Normal", ColX, RowY(helpRow), ColW, RowH, () => OpenHelpLink(key));
                StyleRow(hb.GetComponent<Image>(), RowH);      // CR-624: the kit row plate (it carries its own medallion)
                Icon(hb.transform, "Icon", helpIcon[i], 8f, 8f, 44f).gameObject.SetActive(false);
                Txt(hb.transform, "Label", helpLabel[i], 72f, 0f, 700f, RowH, 28, Ivory3, false);
                helpRow++;
            }
            Button support = Guild3D.PieceButton(help.transform, "Btn_ContactSupport", Guild3D.Settings, "Rail_Row_Normal", ColX, RowY(helpRow), ColW, RowH, () => OpenHelpLink("support"));
            StyleRow(support.GetComponent<Image>(), RowH);
            Icon(support.transform, "Icon", "Icon_Help_Question", 8f, 8f, 44f).gameObject.SetActive(false);
            Txt(support.transform, "Label", StringTable.T("settings.contact_support", "CONTACT SUPPORT"), 72f, 0f, 700f, RowH, 28, Ivory3, false);
            helpRow++;
            if (MyriadOfDragons.Metagame.FeedbackLink.Available(MyriadOfDragons.Metagame.FeedbackLink.ConfiguredUrl()))      // MT-100: an empty feedback URL hides the row
            {
                Button feedback = Guild3D.PieceButton(help.transform, "Btn_SendFeedback", Guild3D.Settings, "Rail_Row_Normal", ColX, RowY(helpRow), ColW, RowH, () => MyriadOfDragons.Metagame.FeedbackLink.OpenForm());
                StyleRow(feedback.GetComponent<Image>(), RowH);
                Txt(feedback.transform, "Label", StringTable.T("settings.send_feedback", "SEND FEEDBACK"), 72f, 0f, 700f, RowH, 28, Ivory3, false);
                helpRow++;
            }
            // CC13: closed-test testers need this button (the Safety module is OFF there), so it is always shown; the text contains no personal data.
            {
                Button diagnostics = Guild3D.PieceButton(help.transform, "Btn_CopyDiagnostics", Guild3D.Settings, "Rail_Row_Normal", ColX, RowY(helpRow), ColW, RowH, () => { MyriadOfDragons.Metagame.FeedbackLink.CopyDiagnostics(); SetStatus(StringTable.T("settings.copied", "Copied")); });
                StyleRow(diagnostics.GetComponent<Image>(), RowH);
                Icon(diagnostics.transform, "Icon", "Icon_Help_Document", 8f, 8f, 44f).gameObject.SetActive(false);
                Txt(diagnostics.transform, "Label", StringTable.T("settings.copy_diagnostics", "COPY DIAGNOSTICS"), 72f, 0f, 700f, RowH, 28, Ivory3, false);
                helpRow++;
            }
            GameObject about = Section(body, "AboutRow", 5);
            int aboutRow = helpRow;
            Text aboutLine = Txt(about.transform, "AboutLine", StringTable.F("settings.about_line", "Myriad of Dragons  ·  Version {0}", Application.version), ColX, RowY(aboutRow), ColW, 30f, 26, Dim3, false);
            aboutLine.horizontalOverflow = HorizontalWrapMode.Overflow;
            aboutLine.verticalOverflow = VerticalWrapMode.Overflow;
            Text aboutTap = Txt(about.transform, "AboutLineTap", string.Empty, ColX, RowY(aboutRow), ColW, RowH, 18, Color.clear, false);
            PerfOverlayTap.Attach(aboutTap);      // CR-379: five taps use the full 64 px About row while the visible line stays 28 px tall.
            helpRow++;
            float backupNoticeY = RowY(aboutRow) + 40f;      // P2690: the 26 px version line has its own band; the note is one 18 px line under it
            Txt(about.transform, "ClosedTestBackupNotice", StringTable.T("closedtest.no_backup_long", "Progress saves on this device only. There is no cloud backup. Reinstalling or clearing app data erases it."), ColX, backupNoticeY, ColW, 28f, 18, Dim3, false);
            float replayY = Mathf.Min(RowY(helpRow), PopY + PopH - RowH - 24f);
            Button replay = Guild3D.PieceButton(about.transform, "Btn_ReplayTutorial", Guild3D.Settings, "Rail_Row_Normal", ColX, replayY, ColW, RowH, () =>
            {
                MyriadOfDragons.UI.GuidedTutorial.MetagameCoachMarks.ClearAll();
                Action replayTutorial = _onReplayTutorial;
                TeardownUI();
                replayTutorial?.Invoke();
            });
            StyleRow(replay.GetComponent<Image>(), RowH);
            Icon(replay.transform, "Icon", "Icon_Help_Question", 8f, 8f, 44f).gameObject.SetActive(false);
            Text replayLabel = Txt(replay.transform, "Label", StringTable.T("settings.replay_tutorial", "REPLAY TUTORIAL"), 72f, 0f, 700f, RowH, 28, Ivory3, false);
            replayLabel.resizeTextForBestFit = true; replayLabel.resizeTextMinSize = 22; replayLabel.resizeTextMaxSize = 28;
            replay.gameObject.SetActive(_onReplayTutorial != null);
            if (MyriadOfDragons.Save.TesterProfileCatalog.IsVisible)
            {
                Button testerTools = Guild3D.PieceButton(about.transform, "Btn_TesterTools", Guild3D.Settings, "Rail_Row_Normal", ColX, RowY(8), ColW, RowH,
                    () => OpenTesterTools(pop.transform));
                StyleRow(testerTools.GetComponent<Image>(), RowH);
                Txt(testerTools.transform, "Label", StringTable.T("settings.tester_tools", "TESTER TOOLS"), 72f, 0f, 700f, RowH, 28, Ivory3, false);
            }
            _sectionLabels.Add(SectionNames[5]); _sectionTops.Add(RowY(0));

            // the one status line of the popup, under the list
            _statusText = Txt(body, "SettingsStatus", "", ColX, PopY + PopH - 64f, ColW, 40f, 24, Gold3, false, TextAnchor.MiddleRight);
            _statusText.gameObject.SetActive(false);

            BuildSectionNavigation();
            AudioLevels.Apply();
            UiMotionKit.AddPress(body.transform);
            UiMotionKit.AddPopIn(_canvasObj);
        }

        private void OpenTesterTools(Transform popup)
        {
            if (_testerToolsSheet != null || popup == null) return;
            _testerToolsSheet = new GameObject("TesterToolsSheet", typeof(RectTransform), typeof(Image));
            _testerToolsSheet.transform.SetParent(popup, false);
            float sheetX = 600f - PopX;
            float sheetY = 304f - PopY;
            Image blocker = _testerToolsSheet.GetComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, 0.45f);
            blocker.raycastTarget = true;
            SetPx(blocker.rectTransform, 0f, 0f, PopW, PopH);
            Image sheet = Guild3D.Piece(_testerToolsSheet.transform, "Sheet", Guild3D.Settings, "Row_Language", sheetX, sheetY, 1040f, 734f, true);
            sheet.type = Image.Type.Sliced;
            Text title = Guild3D.Label(sheet.transform, "Title", StringTable.T("settings.tester_tools", "TESTER TOOLS"), 0f, 0f, 1040f, 70f, 28, Ivory3, true, TextAnchor.MiddleCenter);
            title.horizontalOverflow = HorizontalWrapMode.Overflow; title.verticalOverflow = VerticalWrapMode.Overflow;
            MyriadOfDragons.Save.TesterProfileDefinition[] profiles = MyriadOfDragons.Save.TesterProfileCatalog.Profiles();
            for (int i = 0; i < profiles.Length && i < 4; i++)
            {
                MyriadOfDragons.Save.TesterProfileDefinition testerProfile = profiles[i];
                if (testerProfile == null) continue;
                float profileY = 390f - PopY + i * 138f;
                Button tester = Guild3D.PieceButton(_testerToolsSheet.transform, "Btn_TesterProfile_" + testerProfile.id, Guild3D.Settings, "Rail_Row_Normal", sheetX, profileY, 1040f, 126f, () =>
                {
                    if (MyriadOfDragons.Save.TesterProfileCatalog.Apply(SaveManager.SaveData, testerProfile.id)) SaveSystem.Save(SaveManager.SaveData);
                });
                Image hitImage = tester.GetComponent<Image>();
                hitImage.color = Color.clear;
                Image visual = Guild3D.Piece(tester.transform, "Visual", Guild3D.Settings, "Rail_Row_Normal", 0f, 31f, 1040f, 64f, false);
                StyleRow(visual, 64f);
                Txt(tester.transform, "Label", StringTable.F("settings.tester_profile", "TEST PROFILE: {0}", testerProfile.label), 72f, 0f, 700f, 64f, 24, Ivory3, false);
            }
            Button close = Guild3D.PieceButton(_testerToolsSheet.transform, "Btn_TesterToolsBack", Guild3D.Settings, "Rail_Row_Normal", sheetX, 942f - PopY, 1040f, 64f, CloseTesterTools);
            StyleRow(close.GetComponent<Image>(), 64f);
            Txt(close.transform, "Label", StringTable.T("settings.back", "BACK"), 72f, 0f, 700f, 64f, 28, Ivory3, false);
        }

        private void CloseTesterTools()
        {
            if (_testerToolsSheet == null) return;
            if (Application.isPlaying) Destroy(_testerToolsSheet); else DestroyImmediate(_testerToolsSheet);
            _testerToolsSheet = null;
        }

        private void BuildPortraitRing(Transform parent, string name, float x, float y, float size)
        {
            Image ring = Guild3D.Piece(parent, name + "Ring", "Avatar3DV1", "Ring_Small", x, y, size, size * 492f / 420f);
            PlateField pw = PlateTextField.Load("Ring_Small", "portrait_window", "UI/plate_text_fields_avatar3dv1");
            AddMaskedPortrait(parent, name, x + pw.x0 * size, y + pw.y0 * size * 492f / 420f, (pw.x1 - pw.x0) * size, (pw.y1 - pw.y0) * size * 492f / 420f);
        }

        private void BuildPortraitRingOn(Image card, string name, PlateField f)
        {
            RectTransform cr = card.rectTransform;
            Rect r = new Rect(cr.anchoredPosition.x + f.x0 * cr.sizeDelta.x, -cr.anchoredPosition.y + f.y0 * cr.sizeDelta.y, (f.x1 - f.x0) * cr.sizeDelta.x, (f.y1 - f.y0) * cr.sizeDelta.y);
            AddMaskedPortrait(card.transform.parent, name, r.x, r.y, r.width, r.height);
        }

        private static void AddMaskedPortrait(Transform parent, string name, float x, float y, float w, float h)
        {
            float s = Mathf.Min(w, h);
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Mask));
            go.transform.SetParent(parent, false);
            Image m = go.GetComponent<Image>(); m.sprite = CircleMask(); m.raycastTarget = false;
            go.GetComponent<Mask>().showMaskGraphic = false;
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x + (w - s) * 0.5f, y + (h - s) * 0.5f, s, s);
            var pic = new GameObject("Picture", typeof(RectTransform), typeof(Image));
            pic.transform.SetParent(go.transform, false);
            Image pi = pic.GetComponent<Image>(); pi.sprite = Resources.Load<Sprite>("UI/Portraits/Sovereign"); pi.raycastTarget = false; pi.preserveAspect = true;
            RectTransform pr = (RectTransform)pic.transform; pr.anchorMin = new Vector2(0f, 0f); pr.anchorMax = new Vector2(1f, 1f); pr.offsetMin = new Vector2(-s * 0.25f, -s * 0.9f); pr.offsetMax = new Vector2(s * 0.25f, s * 0.1f);
        }

        private int _restoreRow;
        private GameObject _blockedPopup;
        public GameObject BlockedPopupForTests => _blockedPopup;
        private bool _restoring;

        /// <summary>MT-85: asks the store for the player's earlier purchases and sends each through the server check. One at a time; the status line says what happened.</summary>
        private async Task RestorePurchasesAsync()
        {
            if (_restoring) return;
            _restoring = true;
            try
            {
                SetStatus(StringTable.T("purchasecopy.restore_working", "Checking your purchases..."));
                MyriadOfDragons.Purchasing.PurchaseOutcome outcome = await MyriadOfDragons.Purchasing.PurchaseServices.Current.RestoreAsync();
                SetStatus(MyriadOfDragons.Purchasing.PurchaseCopy.RestoreLine(outcome));
            }
            finally { _restoring = false; }
        }

        public bool RestoreRunningForTests => _restoring;

        private void OpenHelpLink(string key)
        {
            // COMPLIANCE-4: HELP CENTER opens the Legal and About page (links that exist, privacy choices, download my data, version), so it never dead-ends.
            if (key == "help" && !MyriadOfDragons.Metagame.ReviewBuild.IsOn) { LegalAboutPresenter.Show(gameObject, null); return; }
            string url = null;
            foreach (var l in SettingsLinks.Available())
            {
                string lab = (l.Label ?? string.Empty).ToLowerInvariant();
                if (key == "privacy" ? lab.Contains("privacy") : key == "terms" ? lab.Contains("terms") : key == "support" ? (lab.Contains("support") || lab.Contains("contact")) : (lab.Contains("help") || lab.Contains("faq")))
                { url = l.Url; break; }
            }
            if (key == "privacy" && string.IsNullOrEmpty(url)) url = SettingsLinks.PrivacyUrl();
            if (!string.IsNullOrEmpty(url)) MyriadOfDragons.Metagame.ExternalLink.Open(url);
            else SetStatus(StringTable.T("settings.link_later", "That link opens later."));
        }

        // WH-57: the approved UX73 layout: a left rail (profile card on top, one row per section) beside the content. Selecting a row shows that section at the top of the content
        // area and hides the others; every control and gate inside a section is unchanged.
        /// <summary>The label of a Rail_Row_Normal plate: its measured field starts under the dragon medallion in the render, so the text starts clear of it (x 0.27 of the plate).</summary>
        private static Text RailLabel(Image plate, string text, int max, Color color, bool bold, TextAnchor anchor, string name, float plateW = 0f)
        {
            float fl = plateW > 0f ? 0.28f : RailLabelLeft, fr = plateW > 0f ? 0.84f : RailLabelRightForTests;      // CR-622: on the baked plates (373 wide) the label sits between the icon (to x 0.22) and the pointed end (from x 0.88), centred in the plate's height
            Text label = Guild3D.FieldIn(plate.transform, new PlateField(fl, plateW > 0f ? 0.18f : 0.24f, fr, plateW > 0f ? 0.82f : 0.94f), name, text, max, color, bold, anchor);
            // One line, never wrapped: the size is stepped down (floor 14) until the text's own width fits the field between the baked medallion and the chevron.
            if (label.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) label.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 14;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
            float fieldW = (fr - fl) * (plateW > 0f ? plateW : RailW);
            var gen = new TextGenerator();
            for (int size = max; size >= 14; size--)
            {
                label.fontSize = size;
                var settings = label.GetGenerationSettings(new Vector2(10000f, 100f));
                if (gen.GetPreferredWidth(text, settings) / label.pixelsPerUnit <= fieldW || size == 14) break;
            }
            // CR-625: a tab label that still does not fit at the 14 px floor wraps to a second line inside its plate field (best-fit down to 14), never running past the plate
            { var s14 = label.GetGenerationSettings(new Vector2(10000f, 100f)); if (gen.GetPreferredWidth(text, s14) / label.pixelsPerUnit > fieldW) { label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate; label.resizeTextForBestFit = true; label.resizeTextMinSize = 12; label.resizeTextMaxSize = 14; } }
            return label;
        }

        private void BuildSectionNavigation()
        {
            GameObject rail = new GameObject("SettingsSectionNav", typeof(RectTransform));
            rail.transform.SetParent(_canvasObj.transform, false);
            SetPx(rail.GetComponent<RectTransform>(), 0f, 0f, 1920f, 1080f);
            _sectionNavHighlights.Clear();

            // the rail: one row per section, icon then label
            string[] railIcon = { "Icon_Section_Music_64", "Icon_Section_Display_64", "Icon_Section_Notifications_64", "Icon_Section_Language_64", "Icon_Section_Account_64", "Icon_Section_Terms_64" };
            for (int i = 0; i < _sectionLabels.Count; i++)
            {
                int index = i;
                string label = _sectionLabels[i];
                GameObject navObject = new GameObject("Nav_" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                navObject.transform.SetParent(rail.transform, false);
                Rect plateRect = RailPlates[Mathf.Min(i, RailPlates.Length - 1)];
                Guild3D.PlaceTopLeft((RectTransform)navObject.transform, plateRect.x, plateRect.y, plateRect.width, plateRect.height);
                Image navImage = navObject.GetComponent<Image>(); navImage.color = Color.clear; navImage.raycastTarget = true;
                navImage.sprite = Guild3D.Get(Guild3D.Settings, "Rail_Row_Selected"); navImage.preserveAspect = true;      // CR-622: the selected plate is drawn with the kit's selected row (fits the plate at its own 4:1 ratio)
                Button button = navObject.GetComponent<Button>(); button.targetGraphic = navImage; button.transition = Selectable.Transition.None; button.onClick.AddListener(() => SelectSection(index));
                _sectionNavHighlights.Add(navImage);
                Icon(button.transform, "Icon", railIcon[Mathf.Min(i, railIcon.Length - 1)], 0f, 0f, 54f).rectTransform.anchoredPosition = new Vector2(20f, -(plateRect.height - 54f) * 0.5f);
                RailLabel(navImage, label, 24, Guild3D.Ivory, true, TextAnchor.MiddleLeft, "Label", plateRect.width);
            }

            SelectSection(0);
        }

        /// <summary>MT-69: the selected rail row is highlighted and only its section is drawn in the list.</summary>
        private void SelectSection(int index)
        {
            if (_sectionNavHighlights.Count == 0) return;
            _selectedSectionIndex = Mathf.Clamp(index, 0, _sectionNavHighlights.Count - 1);
            for (int i = 0; i < _sectionNavHighlights.Count; i++)
            {
                bool on = i == _selectedSectionIndex;
                _sectionNavHighlights[i].color = on ? Color.white : Color.clear;      // CR-622: the selected tab shows the kit's selected row on its plate
            }
            for (int i = 0; i < _sectionObjects.Count; i++)
                foreach (GameObject go in _sectionObjects[i]) if (go != null) go.SetActive(i == _selectedSectionIndex);
        }

        public int SectionCountForTests => _sectionLabels.Count;
        public int SelectedSectionForTests => _selectedSectionIndex;
        public void SelectSectionForTests(int index) => SelectSection(index);
        public void SelectLanguageForTests(string languageCode) => SelectLanguage(languageCode);

        /// <summary>1920x1080 top-left pixel bounds (left, top, right, bottom) on the full-canvas body.</summary>
        private static void SetPx(RectTransform rect, float left, float top, float right, float bottom)
        {
            if (_remapContentX && !(left <= 0f && right >= 1920f))
            {
                float k = (ContentRight - ContentLeft) / (1872f - 48f);
                if (right - left <= 300f) { float c = ContentLeft + ((left + right) * 0.5f - 48f) * k, h = (right - left) * 0.5f; left = c - h; right = c + h; }
                else { left = ContentLeft + (left - 48f) * k; right = ContentLeft + (right - 48f) * k; }
            }
            rect.anchorMin = new Vector2(left / 1920f, 1f - bottom / 1080f);
            rect.anchorMax = new Vector2(right / 1920f, 1f - top / 1080f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void onToggleFor(string rowName)
        {
            if (rowName == "AudioRow") ToggleAudio();
            else if (rowName == "NotificationsRow") ToggleNotifications();
            else if (rowName == "HapticsRow") { AudioLevels.Haptics = !AudioLevels.Haptics; RefreshAllRows(); }
            else if (rowName == "SkipSpellRow") { AudioLevels.SkipSpellCinematics = !AudioLevels.SkipSpellCinematics; RefreshAllRows(); }      // CR-646
            else ToggleReduceMotion();
        }

        private void SelectLanguage(string languageCode)
        {
            StringTable.Choose(languageCode);
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null) { SetStatus(UnavailableMessage); return; }
            PlayerSettingsService.SetPreferredLanguageCode(profile, languageCode);
            CommitSettings(profile, null);
            Debug.Log("[LANG] chosen=" + StringTable.Current + " live=true");      // CR-494: the new language shows at once: the screen is rebuilt on the Language section, no restart
            if (_canvasObj != null && Application.isPlaying) { BuildUI(); RefreshAllRows(); SelectSection(3); }
        }

        // MS-51 (D90): Delete Account is always shown. DEMO build: labelled DEMO, no real effect. Real build: no deletion service is deployed yet (docs/ACCOUNT_DELETION_AND_DATA),
        // so it says so and offers the support contact when one is configured. When BE-09's endpoint exists, the confirm flow from the doc replaces this body.
        public const string GuestProgressCopy = "Progress is stored on this device’s guest identity and cannot move devices yet."; // ST-18 guest.progress.device_only
        public const string DeleteAccountTitle = "DELETE ACCOUNT";
        public const string DeleteAccountDemoCopy = "Start account deletion.";
        public const string DeleteAccountUnavailableCopy = "Account deletion opens later in the app.";
        private GameObject _deleteConfirm;

        private void OnDeleteAccount()
        {
            if (_deleteConfirm != null || _canvasObj == null) return;
            // MS-54 (UX85_DeleteAccountFlow): the four-step flow. _deleteConfirm marks it open (a plain marker object; the flow owns its own canvas).
            _deleteConfirm = new GameObject("DeleteAccountFlowMarker");
            System.Action closed = () =>
            {
                if (_deleteConfirm == null) return;
                if (Application.isPlaying) Destroy(_deleteConfirm); else DestroyImmediate(_deleteConfirm);
                _deleteConfirm = null;
            };
            // COMPLIANCE-2: a real build gets the end-to-end flow (re-authenticate, type DELETE, server request, neutral offline message); the review build keeps the demo flow.
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn) DeleteAccountFlow.Show(gameObject, closed);
            else AccountDeletionPresenter.Show(gameObject, MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled ? new MyriadOfDragons.Account.FakeAccountDeletionGateway() : new MyriadOfDragons.Account.UnityAccountServerGateway(), LoginProviderConfig.TokenSource, MyriadOfDragons.Account.AccountIdentities.Linked(), closed);
        }

        /// <summary>A button on a Settings3DV1 header plate (blue = Header_Primary, grey = Header_Secondary_Grey for the log out / delete actions), the label in the plate's measured
        /// title field; same child names (Btn_*, Text) as before.</summary>
        private static Button CreateKitActionButton(Transform parent, string name, string label, Vector4 box, Action onClick)
        {
            string piece = name == "Btn_Logout" || name == "Btn_DeleteAccount" || name == "Btn_RequestDataDeletion" || name == "Btn_LogoutCancel" ? "Header_Secondary_Grey" : "Header_Primary";
            Button btn = Guild3D.PieceButton(parent, name, Guild3D.Settings, piece, box.x, box.y, box.z, box.w, () => onClick?.Invoke());
            Guild3D.Field(btn.GetComponent<Image>(), Guild3D.Settings, piece, "title", label, 24, new Color(0.97f, 0.93f, 0.82f), true, TextAnchor.MiddleCenter, "Text");
            btn.gameObject.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier3Utility;
            return btn;
        }

        private static void SetNormalizedRect(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void ToggleAudio()
        {
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null) { SetStatus(UnavailableMessage); return; }
            PlayerSettingsService.SetAudioEnabled(profile, !PlayerSettingsService.GetAudioEnabled(profile));
            CommitSettings(profile, null);
        }

        private void ToggleNotifications()
        {
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null) { SetStatus(UnavailableMessage); return; }
            PlayerSettingsService.SetNotificationsEnabled(profile,
                !PlayerSettingsService.GetNotificationsEnabled(profile));
            CommitSettings(profile, null);
        }

        private void ToggleReduceMotion()
        {
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null) { SetStatus(UnavailableMessage); return; }
            PlayerSettingsService.SetReduceMotionEnabled(profile,
                !PlayerSettingsService.GetReduceMotionEnabled(profile));
            CommitSettings(profile, null);
        }

        private const string UnavailableMessage = "Settings are loading. Try again in a moment.";
        private const string SaveFailedMessage = "Could not save settings. They apply this session only.";

        /// <summary>Persists and reports the real outcome: success shows the given note (or clears the status),
        /// a failed write says so instead of implying the change is stored.</summary>
        private void CommitSettings(PlayerProfile profile, string successNote)
        {
            bool saved = PlayerSettingsService.Persist(profile);
            RefreshAllRows();
            SetStatus(saved ? successNote : SaveFailedMessage);
        }

        private void RestoreDefaults()
        {
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null) { SetStatus(UnavailableMessage); return; }
            PlayerSettingsService.SetAudioEnabled(profile, true);
            PlayerSettingsService.SetNotificationsEnabled(profile, true);
            PlayerSettingsService.SetReduceMotionEnabled(profile, false);
            PlayerSettingsService.SetPreferredLanguageCode(profile, PlayerSettingsCatalog.DefaultLanguageCode);
            CommitSettings(profile, "Defaults restored.");
        }

        // MS-45 N-24: Log Out asks first. Sign-in is anonymous (A1), so ending the session may lose progress on this device. What it does once confirmed
        // (AccountSessionService.TryLogout): writes the local save, then signs out of Unity Authentication and clears its stored session token when signed in;
        // no save file is deleted. The next sign-in is a new guest session.
        public const string LogoutWarningTitle = "LOG OUT?";
        public const string LogoutWarningCopy = "Sign out clears this device's guest identity; progress on this device stays.";
        private GameObject _logoutConfirm;

        public bool LogoutConfirmOpenForTests => _logoutConfirm != null;
        public void OpenLogoutConfirmForTests() => OnLogout();
        public void ConfirmLogoutForTests() => PerformLogout();

        private void OnLogout()
        {
            if (_logoutConfirm != null || _canvasObj == null) return;
            // LOGIN-3: a LINKED player gets the Sign Out screen (UX91 panel 6: the progress-stays-on-this-device warning); a guest keeps the confirm below, whose copy is about the guest identity.
            if (!MyriadOfDragons.Metagame.ReviewBuild.IsOn && AccountLinkPrompt.IsAlreadyLinked())
            {
                _logoutConfirm = new GameObject("LogoutConfirmMarker");      // marks the confirm open; the Sign Out screen owns its own canvas
                LoginSignOutPresenter.Show(gameObject, PerformLogout, DestroyConfirm);
                return;
            }
            _logoutConfirm = new GameObject("LogoutConfirm", typeof(RectTransform), typeof(Image));
            _logoutConfirm.transform.SetParent(_canvasObj.transform, false);
            SetPx(_logoutConfirm.GetComponent<RectTransform>(), 0f, 0f, 1920f, 1080f);
            Image dim = _logoutConfirm.GetComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.74f);
            dim.raycastTarget = true; // modal: nothing underneath takes a tap
            Image modalPlate = Guild3D.Piece(_logoutConfirm.transform, "ModalPlate", Guild3D.Settings, "Row_Language", 460f, 300f, 1000f, 188f);
            Guild3D.Field(modalPlate, Guild3D.Settings, "Row_Language", "label", LogoutWarningTitle, 34, Guild3D.Ivory, true, TextAnchor.MiddleLeft, "TitleText");
            Text body = UISharedFoundation.CreateText(_logoutConfirm.transform, "Body", LogoutWarningCopy, UITextRole.Body, TextAnchor.MiddleCenter,
                Color.white, true, new Vector2(900f, 120f));
            body.fontSize = 26; body.raycastTarget = false;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            SetPx(body.rectTransform, 520f, 510f, 1400f, 620f);
            body.resizeTextForBestFit = true; body.resizeTextMinSize = 18; body.resizeTextMaxSize = 26; body.verticalOverflow = VerticalWrapMode.Truncate;
            CreateKitActionButton(_logoutConfirm.transform, "Btn_LogoutCancel", "CANCEL", new Vector4(520f, 650f, 400f, 120f), DestroyConfirm);
            CreateKitActionButton(_logoutConfirm.transform, "Btn_LogoutConfirm", "LOG OUT", new Vector4(1000f, 650f, 400f, 120f), PerformLogout);
        }

        private void DestroyConfirm()
        {
            if (_logoutConfirm == null) return;
            if (Application.isPlaying) Destroy(_logoutConfirm); else DestroyImmediate(_logoutConfirm);
            _logoutConfirm = null;
        }

        private void PerformLogout()
        {
            if (_logoutConfirm != null) DestroyConfirm();
            PlayerProfile profile = SaveManager.SaveData;
            AccountSessionService.TryLogout(profile, out string message);
            SetStatus(message);
            _onLogoutCompleted?.Invoke(message);
        }

        private void RefreshAllRows()
        {
            PlayerProfile profile = SaveManager.SaveData;
            if (_audioValueText != null)
                _audioValueText.text = PlayerSettingsService.GetAudioEnabled(profile) ? "ON" : "OFF";
            if (_notificationsValueText != null)
                _notificationsValueText.text = PlayerSettingsService.GetNotificationsEnabled(profile) ? "ON" : "OFF";
            if (_reduceMotionValueText != null)
                _reduceMotionValueText.text = PlayerSettingsService.GetReduceMotionEnabled(profile) ? "ON" : "OFF";
            ApplyToggleVisual(_audioValueText);
            ApplyToggleVisual(_notificationsValueText);
            ApplyToggleVisual(_reduceMotionValueText);
            if (_hapticsValueText != null) _hapticsValueText.text = AudioLevels.Haptics ? "ON" : "OFF";
            ApplyToggleVisual(_hapticsValueText);
            if (_skipSpellValueText != null) _skipSpellValueText.text = AudioLevels.SkipSpellCinematics ? "ON" : "OFF";      // CR-646
            ApplyToggleVisual(_skipSpellValueText);

            string code = PlayerSettingsService.GetPreferredLanguageCode(profile);
            string display = PlayerSettingsService.GetPreferredLanguageDisplayName(profile);
            if (_languageValueText != null)
                _languageValueText.text = StringTable.F("settings.selected_language", "Selected: {0} ({1})", display, code);

            for (int i = 0; i < _languageOptionButtons.Count && i < _languageCodes.Count; i++)
            {
                bool selected = string.Equals(_languageCodes[i], code, StringComparison.OrdinalIgnoreCase);
                if (_languageOptionImages[i] != null)
                {
                    _languageOptionImages[i].sprite = Guild3D.Get(Guild3D.Settings, selected ? "Header_Primary" : "Header_Secondary_Grey");
                    _languageOptionImages[i].color = Color.white;
                }
                if (_languageOptionLabels[i] != null)
                {
                    _languageOptionLabels[i].fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
                    _languageOptionLabels[i].color = selected ? Gold3 : Dim3;
                }
            }
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
            {
                _statusText.text = message ?? string.Empty;
                _statusText.gameObject.SetActive(!string.IsNullOrEmpty(message));
            }
        }

        public void TeardownUI()
        {
            CancelActiveTransition();
            _openTransitionTask = Task.CompletedTask;
            _canvasGroup = null;
            _languageOptionButtons.Clear();
            _languageOptionLabels.Clear();
            _languageOptionImages.Clear();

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

    /// <summary>MT-69: the language chat messages are shown in. Empty means the game language. Stored in PlayerPrefs (a display preference, not part of the save profile).</summary>
    public static class ChatLanguagePref
    {
        private const string Key = "mod.chat.language";
        public static string Code { get => PlayerPrefs.GetString(Key, string.Empty); set { PlayerPrefs.SetString(Key, value ?? string.Empty); PlayerPrefs.Save(); } }

        public static string DisplayName()
        {
            string code = Code;
            if (string.IsNullOrEmpty(code)) return StringTable.T("settings.chat_language_same", "Same as game");
            foreach (string[] c in StringTable.Choices) if (c[0] == code) return c[1];
            return StringTable.T("settings.chat_language_same", "Same as game");
        }

        /// <summary>Same as game, then each offered language in turn, then back.</summary>
        public static void Cycle()
        {
            var codes = new List<string> { string.Empty };
            foreach (string[] c in StringTable.Choices) codes.Add(c[0]);
            int at = codes.IndexOf(Code);
            Code = codes[(at + 1) % codes.Count];
        }
    }

    /// <summary>CR-212: the Music / Effects volumes and the Haptics flag of the Settings screen (PlayerPrefs only; no profile or save change). <see cref="Apply"/> sets the global
    /// listener volume from them (the saved Audio on/off still mutes everything); sources that play music or effects scale themselves with <see cref="Music"/> / <see cref="Effects"/>.</summary>
    public static class AudioLevels
    {
        private const string MusicKey = "mod.volume.music", EffectsKey = "mod.volume.effects", HapticsKey = "mod.haptics";
        public static float Music => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 0.7f));
        public static float Effects => Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 0.8f));
        public static bool Haptics { get => PlayerPrefs.GetInt(HapticsKey, 1) != 0; set { PlayerPrefs.SetInt(HapticsKey, value ? 1 : 0); PlayerPrefs.Save(); } }
        /// <summary>CR-646 (FR-437): when true a spell cast plays only a short flash. PlayerPrefs key exactly "skipSpellCinematics", default false, no profile or save change.</summary>
        public const string SkipSpellCinematicsKey = "skipSpellCinematics";
        public static bool SkipSpellCinematics { get => PlayerPrefs.GetInt(SkipSpellCinematicsKey, 0) != 0; set { PlayerPrefs.SetInt(SkipSpellCinematicsKey, value ? 1 : 0); PlayerPrefs.Save(); } }
        public static void SetMusic(float v) { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(v)); PlayerPrefs.Save(); Apply(); }
        public static void SetEffects(float v) { PlayerPrefs.SetFloat(EffectsKey, Mathf.Clamp01(v)); PlayerPrefs.Save(); Apply(); }
        public static void Apply()
        {
            bool enabled = PlayerSettingsService.GetAudioEnabled(SaveManager.SaveData);
            AudioListener.volume = enabled ? Mathf.Max(Music, Effects) : 0f;
        }
    }
}
