using System;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Empire Building Detail popup V1. Overlay on the live Empire screen (does not destroy it).
    /// Guild Hall is non-upgrade. Prison/Embassy use pending-server framing. Duration stays OPEN.
    /// </summary>
    public class EmpireBuildingDetailPresenter : MonoBehaviour
    {
        public const string CanvasName = "EmpireBuildingDetailCanvas";
        /// <summary>K-4: the dimmed Empire terrain behind the sheet: 45 percent brightness, a touch cooler.</summary>
        public static readonly Color BackdropDim = new Color(0.45f, 0.46f, 0.50f, 1f);

        private GameObject _canvasObj;
        private Action _onClose;
        private Action<EmpireBuildingKind> _onV1Upgrade;
        private Action<string> _onOpenFeature;
        /// <summary>P2602: the route to the screens a building function button opens (Deck, Campaign, Cards, Guild): set once by the Home, which owns those screens. Keys: Avatar, Train, Deck, Campaign, Evolve, Skills, Guild.</summary>
        public static Action<string> FeatureRoute;
        private EmpireBuildingKind _kind;
        private Text _statusText;
        private GameObject _upgradeButtonRoot;
        // K-4: the opening animation and the idle life of the sheet (plain state; Update only supplies the clock, AnimateAt is the testable part)
        private RectTransform _panelRt, _backdropRt, _artRt;
        private Image _glow;
        private GameObject _bakedRig;      // P2530: the unscaled rig of the window render (building + camera), destroyed with the screen
        private readonly System.Collections.Generic.List<RectTransform> _motes = new System.Collections.Generic.List<RectTransform>();
        private readonly System.Collections.Generic.List<Image> _moteImages = new System.Collections.Generic.List<Image>();
        private readonly System.Collections.Generic.List<RectTransform> _ambientRise = new System.Collections.Generic.List<RectTransform>();
        private readonly System.Collections.Generic.List<Image> _ambientRiseImages = new System.Collections.Generic.List<Image>();
        private Image _artShimmer;
        private bool _noIntro;
        private float _animClock = -1f;      // < 0 = no animation (EditMode, Reduced Motion)
        public const float SlideSeconds = 0.25f, PushSeconds = 0.55f, SlideDistancePx = 320f;

        /// <summary>K-4: ease-out cubic, 0 to 1.</summary>
        public static float EaseOut(float t) { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }
        /// <summary>K-4: the sheet's slide offset (px, from the right) at a time: SlideDistancePx at 0, 0 from SlideSeconds on, eased out.</summary>
        public static float SlideOffset(float seconds) => SlideDistancePx * (1f - EaseOut(seconds / SlideSeconds));
        /// <summary>K-4: the building's scale at a time: 0.9 growing to 1 over PushSeconds (ease-out, no overshoot).</summary>
        public static float BuildingScale(float seconds) => Mathf.Lerp(0.9f, 1f, EaseOut(seconds / PushSeconds));
        /// <summary>K-4: the UPGRADE button's pulse scale (1 +/- 3.5 percent, about a 1.9 s period).</summary>
        public static float PulseScale(float seconds) => 1f + 0.035f * Mathf.Sin(seconds * 3.3f);

        private void BuildMotes(Transform stage)
        {
            _motes.Clear(); _moteImages.Clear();
            for (int i = 0; i < 14; i++)
            {
                var m = new GameObject("Mote_" + i, typeof(RectTransform), typeof(Image)); m.transform.SetParent(stage, false);
                Image im = m.GetComponent<Image>(); im.sprite = ArcaneUiSprites.Disc(); im.raycastTarget = false; im.color = new Color(1f, 0.9f, 0.65f, 0f);
                var r = im.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); float sz = 5f + (i % 4) * 2.5f; r.sizeDelta = new Vector2(sz, sz);
                _motes.Add(r); _moteImages.Add(im);
            }
        }

        /// <summary>Subtle code-only life for the illustration. The particle character follows the selected structure; Reduced Motion creates none of it.</summary>
        private void BuildAmbientFx(Transform stage)
        {
            _ambientRise.Clear(); _ambientRiseImages.Clear();
            var shimmer = new GameObject("BuildingLightShimmer", typeof(RectTransform), typeof(Image));
            shimmer.transform.SetParent(stage, false);
            _artShimmer = shimmer.GetComponent<Image>();
            _artShimmer.sprite = ArcaneUiSprites.Disc(); _artShimmer.raycastTarget = false;
            _artShimmer.color = new Color(1f, 0.92f, 0.68f, 0f);
            RectTransform sr = _artShimmer.rectTransform;
            sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(0f, 1f);
            sr.sizeDelta = new Vector2(150f, 690f);

            bool fountain = _kind == EmpireBuildingKind.Embassy;
            bool smoke = _kind == EmpireBuildingKind.Quarry || _kind == EmpireBuildingKind.Barracks ||
                _kind == EmpireBuildingKind.TrainingGrounds || _kind == EmpireBuildingKind.Storage;
            string particleName = fountain ? "FountainSparkle_" : smoke ? "RisingDust_" : "TorchSpark_";
            Color particleColor = fountain ? new Color(0.62f, 0.88f, 1f, 0f)
                : smoke ? new Color(0.72f, 0.68f, 0.60f, 0f)
                : new Color(1f, 0.70f, 0.30f, 0f);
            int count = fountain ? 10 : 8;
            for (int i = 0; i < count; i++)
            {
                var p = new GameObject(particleName + i, typeof(RectTransform), typeof(Image));
                p.transform.SetParent(stage, false);
                Image image = p.GetComponent<Image>(); image.sprite = ArcaneUiSprites.Disc(); image.raycastTarget = false; image.color = particleColor;
                RectTransform rect = image.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
                float size = fountain ? 4f + i % 3 * 2f : smoke ? 18f + i % 3 * 7f : 5f + i % 3 * 2f;
                rect.sizeDelta = new Vector2(size, smoke ? size * 0.72f : size);
                _ambientRise.Add(rect); _ambientRiseImages.Add(image);
            }
        }

        /// <summary>K-4: poses every animated piece at t seconds since the sheet opened: the sheet slides in from the right (250 ms, ease-out), the building scales up from 0.9 with a soft glow, the backdrop pushes in a few percent, the UPGRADE button pulses, motes drift up.</summary>
        public void AnimateAt(float t)
        {
            if (_panelRt != null) { float dx = SlideOffset(t); _panelRt.offsetMin = new Vector2(dx, 0f); _panelRt.offsetMax = new Vector2(dx, 0f); }
            if (_artRt != null) _artRt.localScale = Vector3.one * BuildingScale(t);
            if (_backdropRt != null) _backdropRt.localScale = Vector3.one * (1f + 0.05f * EaseOut(t / PushSeconds));
            if (_glow != null) { Color c = _glow.color; c.a = Mathf.Lerp(0f, 0.22f, EaseOut(t / PushSeconds)) * (0.85f + 0.15f * Mathf.Sin(t * 1.7f)); _glow.color = c; }
            if (_upgradeButtonRoot != null && _upgradeButtonRoot.activeSelf) _upgradeButtonRoot.transform.localScale = Vector3.one * PulseScale(t);
            for (int i = 0; i < _motes.Count; i++)
            {
                float period = 7f + (i % 5), phase = (t / period + i * 0.137f) % 1f;
                float x = 130f + ((i * 211f) % 1000f) + Mathf.Sin(t * 0.6f + i) * 18f, y = -(950f - phase * 800f);
                _motes[i].anchoredPosition = new Vector2(x, y);
                Color c = _moteImages[i].color; c.a = 0.5f * Mathf.Sin(phase * Mathf.PI) * Mathf.Clamp01(t / 0.6f); _moteImages[i].color = c;
            }
            if (_artShimmer != null)
            {
                float sweep = (t / 8f) % 1f;
                _artShimmer.rectTransform.anchoredPosition = new Vector2(170f + sweep * 820f, -175f);
                Color c = _artShimmer.color; c.a = 0.055f * Mathf.Sin(sweep * Mathf.PI); _artShimmer.color = c;
            }
            bool fountain = _kind == EmpireBuildingKind.Embassy;
            bool smoke = _kind == EmpireBuildingKind.Quarry || _kind == EmpireBuildingKind.Barracks ||
                _kind == EmpireBuildingKind.TrainingGrounds || _kind == EmpireBuildingKind.Storage;
            for (int i = 0; i < _ambientRise.Count; i++)
            {
                float period = fountain ? 3.8f + i % 3 : smoke ? 8f + i % 4 : 4.8f + i % 3;
                float phase = (t / period + i * 0.173f) % 1f;
                float baseX = fountain ? 390f + (i % 2) * 410f : smoke ? 350f + (i * 97f) % 500f : 300f + (i % 3) * 250f;
                float travel = fountain ? 210f : smoke ? 260f : 150f;
                _ambientRise[i].anchoredPosition = new Vector2(baseX + Mathf.Sin(t * 0.7f + i) * 14f, -(790f - phase * travel));
                Color c = _ambientRiseImages[i].color; c.a = (smoke ? 0.12f : 0.34f) * Mathf.Sin(phase * Mathf.PI); _ambientRiseImages[i].color = c;
            }
        }
        /// <summary>Tests: the animation clock is running (never in EditMode or under Reduced Motion).</summary>
        public bool AnimatingForTests => _animClock >= 0f;

        public GameObject CanvasObjectForTests => _canvasObj;
        public EmpireBuildingKind KindForTests => _kind;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public bool UpgradeButtonActiveForTests =>
            _upgradeButtonRoot != null && _upgradeButtonRoot.activeSelf;

        /// <summary>Exposed for tests: the bound state-atmosphere overlay Image, if any (null when
        /// this kind has no upgrade ladder, or the asset failed to load).</summary>
        public Image UpgradeOverlayForTests =>
            _canvasObj != null ? _canvasObj.transform.Find("DetailPanel/StateAtmosphere_Upgrade")?.GetComponent<Image>() : null;

        public Image MaterialsCostOverlayForTests =>
            _canvasObj != null ? _canvasObj.transform.Find("DetailPanel/StateAtmosphere_MaterialsCost")?.GetComponent<Image>() : null;

        public void Initialize(EmpireBuildingKind kind, Action onClose,
            Action<EmpireBuildingKind> onV1Upgrade = null, Action<string> onOpenFeature = null)
        {
            _kind = kind;
            _onClose = onClose;
            _onV1Upgrade = onV1Upgrade;
            if (onOpenFeature != null) _onOpenFeature = onOpenFeature;
            BuildUI();
        }

        public void OpenBuildingForTests(EmpireBuildingKind kind)
        {
            Initialize(kind, _onClose, _onV1Upgrade);
        }

        public EmpireBuildingDetailUpgradeResult PressUpgradeForTests() => OnUpgradePressed();

        // ------------------------------------------------------------------------------------------------
        // The approved shell (RevampV2Approved/BuildingDetail/building_detail_v2, owner-approved) is a complete
        // composition: it already draws the "EMPIRE BUILDING" header, the close X, the description/benefit/milestone/
        // requirements/duration/prerequisite wells, the UPGRADE and VIEW REQUIREMENTS buttons and the footer.
        // The runtime therefore adds NO second title, Back, Upgrade or footer label. What it does own is data:
        // name/level/purpose, current + next benefit, cost and duration are printed over small plates that cover the
        // shell's baked bracketed placeholders ("Lv. [N]", "[Current Benefit Description Goes Here]", "Resource A
        // [0 / --]", "[--:--:--]" ...), and the controls are transparent hit regions over the shell's own X, UPGRADE and
        // VIEW REQUIREMENTS art. Rectangles are measured from the 1672x941 shell art (top-left origin).
        // ------------------------------------------------------------------------------------------------
        public const float ArtWidth = 1672f;
        public const float ArtHeight = 941f;
        /// <summary>Art rows above this are the real panel; below it the shell paints inert "VARIANT ONLY" cards.</summary>
        public const float PanelVisibleArtHeight = 668f;

        /// <summary>UIUX compact handoff: ONE detail surface at (640,176,744,566) on the 1920x1080 canvas (left, top, width, height).
        /// It shows the approved shell's right-hand detail column only (this art region), so the popup carries no baked model well
        /// or "VARIANT ONLY" strip; the building artwork lives in the Empire screen's own well (64,176,552,566).</summary>
        public static readonly Rect SurfacePx = new Rect(640f, 176f, 744f, 566f);
        public static readonly Rect SurfaceCropArt = new Rect(805f, 10f, 867f, 660f);
        // The approved Embassy shell (APPROVED_ART/EMPIRE/Embassy_DetailShell_CropSafe_1920x1080) is a full-canvas composition: a window
        // on the left (the Empire's own building well shows through it) and a dark detail panel on the right (inner area about
        // x 1205..1835, y 222..905). It is drawn whole, full screen; the runtime prints its own labels and values on the panel and
        // owns every control (the art has no baked text or buttons).
        private const string EmbassyShellNormalResourcePath = "UI/Empire/BuildingDetail/Embassy_Detail_Shell_Normal_1920x1080";
        // The approved Embassy shell is a still composition (no motion variant), so Reduced Motion uses the same file.
        private const string EmbassyShellReducedResourcePath = EmbassyShellNormalResourcePath;

        /// <summary>Art-space rect (1672x941 top-left) -> fractions of the detail surface (bottom-left anchors).</summary>
        public static Rect ArtToSurface(Rect art) => Rect.MinMaxRect(
            (art.xMin - SurfaceCropArt.xMin) / SurfaceCropArt.width, 1f - (art.yMax - SurfaceCropArt.yMin) / SurfaceCropArt.height,
            (art.xMax - SurfaceCropArt.xMin) / SurfaceCropArt.width, 1f - (art.yMin - SurfaceCropArt.yMin) / SurfaceCropArt.height);

        public static readonly Rect TitlePlateArt = new Rect(830f, 38f, 695f, 112f);
        public static readonly Rect NameArt = new Rect(835f, 44f, 330f, 58f);
        public static readonly Rect LevelArt = new Rect(1170f, 52f, 340f, 46f);
        public static readonly Rect PurposeArt = new Rect(835f, 100f, 685f, 46f);
        public static readonly Rect CurrentBenefitArt = new Rect(893f, 213f, 279f, 58f);
        public static readonly Rect NextBenefitArt = new Rect(1297f, 213f, 268f, 58f);
        public static readonly Rect CostArt = new Rect(838f, 432f, 322f, 108f);
        public static readonly Rect DurationArt = new Rect(1208f, 424f, 402f, 54f);
        public static readonly Rect PrerequisiteArt = new Rect(1198f, 530f, 405f, 40f);
        // Status strip directly under the detail surface (art-space, just below the crop).
        public static readonly Rect FooterTextArt = new Rect(815f, 676f, 850f, 56f);
        public static readonly Rect ModelWellArt = new Rect(110f, 100f, 630f, 430f);
        public static readonly Rect UpgradeHitArt = new Rect(920f, 585f, 555f, 70f);
        public static readonly Rect RequirementsHitArt = new Rect(1410f, 518f, 202f, 44f);
        // Large, reachable X target (~105px on the 1080p canvas), centered on the shell's baked X and inside its bounds.
        // The shell's baked X (centre 1622,45) at the handoff's 64px target (75 art px at this scale).
        public static readonly Rect CloseHitArt = new Rect(1585f, 8f, 75f, 75f);

        // Baked placeholder regions covered by plates (the shell's own header labels stay visible).
        private static readonly Rect[] PlaceholderPlatesArt =
        {
            new Rect(830f, 38f, 695f, 112f),      // "STRONGHOLD Lv. [N]" + baked description
            new Rect(1105f, 188f, 67f, 20f),      // Current Benefit "Lv. [N]"
            new Rect(893f, 215f, 279f, 48f),      // "[Current Benefit Description Goes Here]"
            new Rect(1520f, 188f, 82f, 20f),      // Next Benefit "Lv. [N+1]"
            new Rect(1297f, 215f, 268f, 48f),     // "[Next Benefit Description Goes Here]"
            new Rect(893f, 326f, 257f, 24f),      // "[Milestone Description Goes Here]"
            new Rect(1495f, 318f, 75f, 24f),      // Milestone "Lv. [N+5]"
            new Rect(832f, 415f, 332f, 150f),     // "Resource A-D  [0 / --]"
            new Rect(1198f, 412f, 420f, 74f),     // "Base/Adjusted Duration  [--:--:--]"
            new Rect(1198f, 538f, 205f, 24f),     // "[Prerequisite Description Goes Here]"
            new Rect(810f, 674f, 860f, 62f),      // footer status strip under the surface
        };

        private static readonly Color PlateColor = new Color(0.07f, 0.075f, 0.082f, 1f);
        /// <summary>Plates are grown a few px past each baked placeholder so no bracket edge peeks out.</summary>
        private const float PlateMarginX = 6f, PlateMarginY = 3f;
        private Text _footerText;

        public Text FooterTextForTests => _footerText;

        private static void SetArtRect(RectTransform rect, Rect art)
        {
            Rect f = ArtToSurface(art);
            SetNorm(rect, f.xMin, f.yMin, f.xMax, f.yMax);
        }

        /// <summary>Runtime data for a slot that sits over a baked placeholder must never itself be a placeholder:
        /// any bracketed marker ("[runtime]", "[N]") or unresolved value drops the whole line rather than reaching the
        /// player. Nothing is substituted or invented.</summary>
        public static string PlayerCopy(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            if (text.IndexOf('[') >= 0 && text.IndexOf(']') > text.IndexOf('[')) return string.Empty;
            // Version tags such as "(v1)" are developer annotations, not player copy.
            return text.Replace(" (v1)", string.Empty).Replace(" (v2)", string.Empty).Trim();
        }

        /// <summary>"30m — Build duration uses the locked ..." -> "30m": the pacing note is design copy, not player text.</summary>
        /// <summary>P2682: "38m" read as "38M" (millions) in the small-caps face: spell the unit ("38 min", "2 h 10 min", "1 d 3 h").</summary>
        public static string DurationWords(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            string v = System.Text.RegularExpressions.Regex.Replace(value, @"(\d+)\s*d\b", "$1 d");
            v = System.Text.RegularExpressions.Regex.Replace(v, @"(\d+)\s*h\b", "$1 h");
            v = System.Text.RegularExpressions.Regex.Replace(v, @"(\d+)\s*m\b", "$1 min");
            return System.Text.RegularExpressions.Regex.Replace(v, @"(\d+)\s*s\b", "$1 s");
        }

        public static string DurationValue(string durationLine)
        {
            string clean = PlayerCopy(durationLine);
            int cut = clean.IndexOf(" — ", StringComparison.Ordinal);
            return cut > 0 ? clean.Substring(0, cut) : clean;
        }

        private void BuildUI()
        {
            TeardownUI();
            // Do not CleanupStaleMetagameCanvases — EmpireCanvas must stay underneath.

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 40;
            UiBackButton.Create(_canvasObj.transform, Close, "Btn_Back");

            GameObject dim = new GameObject("Dimmer", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(dim.GetComponent<RectTransform>());
            Image dimImg = dim.GetComponent<Image>();
            dimImg.raycastTarget = true;

            // Every building uses the approved Embassy-standard shell (APPROVED_ART/EMPIRE/Embassy_DetailShell_CropSafe, full canvas). The
            // generic building_detail_v2 shell remains only as the fallback if that sprite is missing (or forced by tests).
            // CR-22: the approved KIT_EMPIRE_STATES_V1 upgrade-panel shell leads for every building; the Embassy shell stays only as the fallback.
            Sprite kitShell = ForceGenericShellForTests ? null : SheetSprite("Frame_SideSheet");      // CR-167: the EmpireBuildingSheet3DV1 frame (the old green ES_Upgrade kit is gone)
            Sprite panelSprite = kitShell;      // one shell kit: EmpireBuildingSheet3DV1. The older Embassy shell is no longer a fallback layer.
            bool approvedShell = kitShell != null;
            if (panelSprite == null)
                panelSprite = Resources.Load<Sprite>("UI/RevampV2Approved/BuildingDetail/building_detail_v2");
            // Approved shell: opaque dark behind it, so none of the Empire screen (Back, AVATAR, Gold ...) ghosts through the frame. The
            // generic popup keeps its 0.9 dim over the live Empire screen.
            dimImg.color = approvedShell ? new Color(0.09f, 0.10f, 0.13f, 1f) : new Color(0.02f, 0.03f, 0.04f, 0.9f);      // CR-171: a dusk scene tone, not black (the figure is feathered into it)

            // The shell's left window shows the selected building's own artwork (never an empty hole), under a soft vignette.
            if (approvedShell) BuildWindowArt(_canvasObj.transform);

            GameObject panel = new GameObject("DetailPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_canvasObj.transform, false);
            Image panelImg = panel.GetComponent<Image>();
            Color panelFallback = new Color(0.10f, 0.09f, 0.08f, 0.96f);
            // docs/REVAMP_V2_APPROVAL_REGISTRY.md's `04_building_detail.png` row - Zihan direct
            // owner approval, 2026-09-12 (863f2115). Falls back to the original flat panel colour
            // (unchanged) if the sprite ever fails to load.
            if (kitShell != null)
            {
                panelImg.sprite = null; // the kit shell is a child ("Shell") so it keeps its own 1881x1028 size on the full-canvas panel
                panelImg.color = Color.clear;
            }
            else if (panelSprite != null)
            {
                panelImg.sprite = approvedShell ? panelSprite : SurfaceSprite(panelSprite);
                panelImg.color = Color.white;
                panelImg.type = Image.Type.Simple;
            }
            else
            {
                panelImg.color = panelFallback;
            }
            panelImg.raycastTarget = false;
            RectTransform surface = panel.GetComponent<RectTransform>();
            if (approvedShell) SetNorm(surface, 0f, 0f, 1f, 1f); // full-canvas composition
            else SetNorm(surface, SurfacePx.xMin / 1920f, 1f - SurfacePx.yMax / 1080f, SurfacePx.xMax / 1920f, 1f - SurfacePx.yMin / 1080f);

            // Tapping the dimmed area OUTSIDE the panel dismisses the popup (taps on the panel itself are ignored).
            // A pointer handler on the existing dimmer - no Button, no additional raycast layer.
            // Approved shell: it fills the screen, so dismissal is only through the close button (no outside area to tap).
            if (!approvedShell) dim.AddComponent<OutsidePanelDismiss>().Configure(panel.GetComponent<RectTransform>(), Close);

            _panelRt = approvedShell ? surface : null;
            if (approvedShell) BuildShellBody(panel.transform);
            else BuildBody(panel.transform, panelSprite != null);
            if (approvedShell && Application.isPlaying && !MotionPolicy.ReduceMotion) { _animClock = _noIntro ? SlideSeconds + PushSeconds : 0f; AnimateAt(_animClock); }      // K-4: opens with the slide / push-in; the pose of t = 0 is applied before the first frame draws
            _builtState = EmpireBuildingPlateStates.Resolve(EmpireDemoBuildings.ViewOf(SaveManager.SaveData), _kind);
        }

        /// <summary>Tests that describe the generic (building_detail_v2) shell set this so every building draws it instead of the approved shell.</summary>
        public static bool ForceGenericShellForTests;

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> WindowArtCache =
            new System.Collections.Generic.Dictionary<string, Sprite>();
        /// <summary>CR-57 (UX75 scene-blended side-sheet): the selected building's OWN approved illustration is the scene (cover-fit over the left of the screen, never stretched),
        /// a gradient melts it into the dark side-sheet on the right, and a soft bottom shade grounds it. The painting's palace is only a sample.</summary>
        private static readonly System.Collections.Generic.Dictionary<Sprite, Sprite> FeatherCache = new System.Collections.Generic.Dictionary<Sprite, Sprite>();

        /// <summary>CR-171: a copy of the illustration whose alpha falls off smoothly over the outer 16 percent of each edge (read back through a render texture, so a non-readable import works).</summary>
        private static Sprite FeatheredCopy(Sprite src)
        {
            if (src == null) return null;
            if (FeatherCache.TryGetValue(src, out Sprite hit) && hit != null) return hit;
            Texture2D tex = src.texture;
            int w = Mathf.Min(tex.width, 1024), h = Mathf.Min(tex.height, 1024);
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tex, rt);
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            Color32[] px = copy.GetPixels32();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = Mathf.Min(x, w - 1 - x) / (w * 0.16f), fy = Mathf.Min(y, h - 1 - y) / (h * 0.16f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(fx, fy)));
                    float dx = (x - (w - 1) * 0.5f) / (w * 0.5f), dy = (y - (h - 1) * 0.5f) / (h * 0.5f);      // CR-211 (13): a round fade too, so the dark square behind the castle melts into the scene
                    a *= 1f - Mathf.SmoothStep(0.62f, 1.0f, Mathf.Sqrt(dx * dx + dy * dy));
                    Color32 c = px[y * w + x]; c.a = (byte)(c.a * a); px[y * w + x] = c;
                }
            copy.SetPixels32(px); copy.Apply(false, true);
            Sprite s = Sprite.Create(copy, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            s.name = src.name + "_feathered";
            FeatherCache[src] = s;
            return s;
        }

        /// <summary>Legacy sprite lookup retained for callers/tests; the detail artwork path below now requires a baked Baked3D prefab and does not display these illustrations.</summary>
        public static Sprite WindowArtFor(EmpireBuildingKind kind)
        {
            string key = kind.ToString();
            if (WindowArtCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            string set = kind == EmpireBuildingKind.Castle || kind == EmpireBuildingKind.Barracks || kind == EmpireBuildingKind.Storage || kind == EmpireBuildingKind.Academy ? "UX42"
                : kind == EmpireBuildingKind.Gate ? "UX88" : kind == EmpireBuildingKind.TrainingGrounds || kind == EmpireBuildingKind.Quarry || kind == EmpireBuildingKind.Embassy ? "UX45" : "UX46";
            Sprite model3d = Resources.Load<Sprite>(EmpireBaseMap.Buildings3DFolder + key);      // CR-619: the 3D building render leads for every kind that has one; the 2D UX illustration and the V1 isometric are fallbacks only
            if (model3d != null) { WindowArtCache[key] = model3d; return model3d; }
            Sprite approved = Resources.Load<Sprite>("UI/Empire/BuildingDetail/" + set + "_" + key + "_1024x1024");
            if (approved != null) { WindowArtCache[key] = approved; return approved; }
            string iso = ArtResourcePathFor(kind);
            Sprite sprite = iso != null ? Resources.Load<Sprite>(iso) : null;
            if (sprite != null) WindowArtCache[key] = sprite;
            return sprite;
        }

        private void BuildWindowArt(Transform canvas)
        {
            // K-4: ONE backdrop, the Empire's own terrain at 45 percent brightness (the old city jpg is a night picture, mean about 28 of 255, and a 0.55 black shade on top of it read as flat black).
            // The Home's painted terrain (BareLandBase3D, the ground the 3D Home is laid on) is tinted to 0.45 with a cool bias; the city picture stays only as the fallback.
            var backdropGo = new GameObject("BuildingDetailDarkPlate", typeof(RectTransform), typeof(Image));
            backdropGo.transform.SetParent(canvas, false); UISharedFoundation.StretchFull(backdropGo.GetComponent<RectTransform>());
            Image backdrop = backdropGo.GetComponent<Image>(); backdrop.color = new Color(0.035f, 0.045f, 0.075f, 1f);
            backdrop.raycastTarget = false; _backdropRt = backdrop.rectTransform;
            var shade = new GameObject("BackdropShade", typeof(RectTransform), typeof(Image));
            shade.transform.SetParent(canvas, false); UISharedFoundation.StretchFull(shade.GetComponent<RectTransform>());
            Image si = shade.GetComponent<Image>(); si.color = new Color(0.03f, 0.04f, 0.07f, 0.12f); si.raycastTarget = false;      // a soft edge shade only: the brightness is the tint above

            // CR-321 (e): the picture follows the building's level band (T1 1-9, T2 10-19, T3 20-30) from the same Buildings3D art the Empire map uses
            Sprite tierArt = null;
            if (Array.IndexOf(EmpireBaseMap.Kinds3D, _kind.ToString()) >= 0)      // CR-619: every Kinds3D building shows its 3D tier render (no stored level = tier 1), never the 2D illustration
                tierArt = Resources.Load<Sprite>(EmpireBaseMap.Buildings3DFolder + _kind + EmpireBaseMap.TierSuffix(Mathf.Max(1, EmpireBuildingLevels.LevelOf(SaveManager.SaveData, _kind))));
            int closeLevel = Mathf.Max(1, EmpireBuildingLevels.LevelOf(SaveManager.SaveData, _kind));
            Sprite newTierArt = BuildingCloseUpFx.NewTierArt(_kind.ToString(), closeLevel);      // CR-1369 (P1369): CU's imported tier piece (World/Buildings/<Kind>_T1..T3, 1024 transparent) leads; the legacy 3D render stays the fallback (the Castle: its S-pieces are not in yet)
            bool newArt = newTierArt != null; if (newArt) tierArt = newTierArt;
            string bakedName = _kind == EmpireBuildingKind.Castle ? "Castle_S" + Mathf.Clamp(Mathf.Max(1, closeLevel) >= 25 ? 4 : Mathf.Max(1, closeLevel) >= 19 ? 3 : Mathf.Max(1, closeLevel) >= 13 ? 2 : 1, 1, 4) : _kind + "_T1";
            GameObject bakedPrefab = Resources.Load<GameObject>("Baked3D/" + bakedName);
            if (bakedPrefab == null) return;
            Sprite art = tierArt;
            // The building lives in a masked stage that ends where the side sheet begins: nothing of it (or of its ambience rig) can spill into, or be cut off against, the sheet.
            var stage = new GameObject("WindowStage", typeof(RectTransform), typeof(RectMask2D));
            stage.transform.SetParent(canvas, false);
            SetPx((RectTransform)stage.transform, 72f, 170f, 760f, 650f);
            // K-4: a soft warm glow behind the building (it pulses slowly) and a few ambient motes drifting up through the stage
            {   // P2534: a dark vertical gradient fills the window (the plate's own night tone), edge to edge: no disc, no hard arc
                var gtex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int gy = 0; gy < 64; gy++) { float gt = gy / 63f; gtex.SetPixel(0, gy, Color.Lerp(new Color(0.07f, 0.075f, 0.10f, 1f), new Color(0.025f, 0.03f, 0.05f, 1f), gt)); }
                gtex.Apply();
                var gbk = new GameObject("WindowBackdrop", typeof(RectTransform), typeof(Image)); gbk.transform.SetParent(stage.transform, false);
                Image gimg = gbk.GetComponent<Image>(); gimg.sprite = Sprite.Create(gtex, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f)); gimg.raycastTarget = false; gimg.color = new Color(1f, 1f, 1f, 0f);      // P2651: the window gradient was a visibly different rectangle on the page: the building now renders straight onto the page (transparent render texture)
                UISharedFoundation.StretchFull(gimg.rectTransform);
            }
            var glowGo = new GameObject("WindowGlow", typeof(RectTransform), typeof(Image)); glowGo.transform.SetParent(stage.transform, false);
            _glow = glowGo.GetComponent<Image>(); _glow.sprite = ArcaneUiSprites.Disc(); _glow.color = new Color(1f, 0.82f, 0.5f, 0.22f); _glow.raycastTarget = false; _glow.enabled = false;      // P2534: the warm disc behind the building (a brown hard-edged arc against the stage mask) is replaced by the dark gradient backdrop below
            var gr = _glow.rectTransform; gr.anchorMin = gr.anchorMax = gr.pivot = new Vector2(0f, 1f); gr.sizeDelta = new Vector2(860f, 760f); gr.anchoredPosition = new Vector2(-86f, 140f);      /* P2530: centred on the window (it sat 490 px right and was cut by the stage edge) */      // CR-1279: 200 px to the right with the building
            if (!MotionPolicy.ReduceMotion) BuildMotes(stage.transform);
            GameObject go = new GameObject("WindowArt", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(stage.transform, false);
            Image img = go.GetComponent<Image>();
            img.sprite = tierArt != null ? art : FeatheredCopy(art);      // the square illustration of a kind with no 3D model fades at its edges; the 3D render is shown whole
            img.preserveAspect = true;
            img.raycastTarget = false;
            {
                // The clean plate remains the UI shell; the prefab is rendered into the same left window.
                img.enabled = false;
                // P2530: the building and its camera stand in their OWN unscaled rig, far from the scene, not under the canvas stage. Under a scaled canvas (the capture's ScreenSpaceCamera canvas is about 0.002) the building was a few millimetres wide and the camera sat closer than its 0.01 near plane: the render was EMPTY (the Academy window showed only the glow disc).
                if (_bakedRig != null) { if (Application.isPlaying) Destroy(_bakedRig); else DestroyImmediate(_bakedRig); }
                foreach (GameObject stale in GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None)) if (stale != null && stale.name == "BakedBuildingRig") { if (Application.isPlaying) Destroy(stale); else DestroyImmediate(stale); }      // P2535: no rig of an earlier screen stands at the same spot
                _bakedRig = new GameObject("BakedBuildingRig"); _bakedRig.transform.position = new Vector3(0f, -3000f, 0f);
                GameObject baked = Instantiate(bakedPrefab, _bakedRig.transform);
                baked.name = "BakedBuilding_" + bakedName;
                foreach (SpriteRenderer fxSprite in baked.GetComponentsInChildren<SpriteRenderer>(true)) fxSprite.gameObject.SetActive(false);      // P2660: the smoke puffs and torch flames are sprite effects of the Home living scene: they floated detached above and below the building in this render
                foreach (ParticleSystem fxParticles in baked.GetComponentsInChildren<ParticleSystem>(true)) fxParticles.gameObject.SetActive(false);
                Renderer renderer = baked.GetComponentInChildren<Renderer>();
                if (renderer != null)
                {
                    Bounds bounds = renderer.bounds;      // P2525 (owner round 4, 02): the framing used the FIRST renderer only (a small part): the whole building is framed from the bounds of ALL its renderers
                    foreach (Renderer r in baked.GetComponentsInChildren<Renderer>()) if (r != null && r.enabled) bounds.Encapsulate(r.bounds);
                    GameObject cameraGo = new GameObject("BakedBuildingCamera", typeof(Camera)); cameraGo.transform.SetParent(_bakedRig.transform, false);
                    Camera camera = cameraGo.GetComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0f, 0f, 0f, 0f); camera.orthographic = true; camera.cullingMask = 1 << baked.layer; camera.nearClipPlane = 0.01f; camera.farClipPlane = 100f;
                    camera.transform.position = bounds.center + new Vector3(0f, bounds.extents.y * 0.35f, -Mathf.Max(bounds.extents.x, bounds.extents.z) * 4f);
                    camera.transform.LookAt(bounds.center);      // P2525: centred on the building, not on a point above its middle
                    camera.orthographicSize = Mathf.Max(bounds.extents.y, Mathf.Max(bounds.extents.x, bounds.extents.z)) * 1.18f;      // P2525: the building fills the window (it was 1.25 / 1.35 of its extents on the first renderer)
                    RenderTexture target = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32); target.name = bakedName + "_DetailRT"; camera.targetTexture = target;
                    var renderGo = new GameObject("WindowRender", typeof(RectTransform), typeof(RawImage)); renderGo.transform.SetParent(go.transform, false); UISharedFoundation.StretchFull((RectTransform)renderGo.transform);      // P2475: a GameObject holds ONE Graphic (go already has the Image), so AddComponent<RawImage> returned null and render.texture threw the NullReferenceException that failed the whole screen
                    RawImage render = renderGo.GetComponent<RawImage>(); render.texture = target; render.color = Color.white; render.raycastTarget = false;
                    var square = renderGo.AddComponent<AspectRatioFitter>(); square.aspectMode = AspectRatioFitter.AspectMode.FitInParent; square.aspectRatio = 1f;      // P2525: the render texture is square: it is fitted and centred in the window, never stretched
                }
            }
            // No ambience rig here: its banner/torch/window quads read as torn rectangular fragments of the render. The detail shows the clean building only.
            // pixels inside the stage (stage origin = canvas top-left): the whole building, aspect kept, centred in the scene area left of the sheet
            RectTransform ir = img.rectTransform;      // pixels inside the stage, not canvas fractions (the stage is smaller than the canvas)
            ir.anchorMin = ir.anchorMax = new Vector2(0f, 1f); ir.sizeDelta = new Vector2(760f, 650f);
            ir.pivot = new Vector2(0f, 1f); ir.anchoredPosition = Vector2.zero; _artRt = ir;      // P2511: exact left render window x=72..832, y=170..820
            if (!MotionPolicy.ReduceMotion && _bakedRig == null) BuildAmbientFx(stage.transform);      // P2660: not over the 3D render: its smoke puffs and flame icons floated detached above and below the building
            if (tierArt != null && _bakedRig == null) BuildingCloseUpFx.Attach(img, _kind.ToString(), closeLevel, newArt);      // CR-1283 (P1283): banners, torches and smoke from the owner's 12 fps sheets, anchored in the art's own 1024 space (Config/building_close_fx.json)

            // AN-77 owns the future worker visuals. This stable, intentionally empty slot reserves their art-space without inventing stand-ins.
            var workers = new GameObject("NpcWorkers", typeof(RectTransform));
            workers.transform.SetParent(stage.transform, false);
            RectTransform workersRect = (RectTransform)workers.transform;
            workersRect.anchorMin = workersRect.anchorMax = workersRect.pivot = new Vector2(0f, 1f);
            workersRect.sizeDelta = new Vector2(780f, 300f);
            workersRect.anchoredPosition = new Vector2(240f, -700f);
        }

        /// <summary>The approved shell resource. Every building uses it now (owner 2026-10-11: "same shell for every building"); Reduced Motion
        /// falls back to the same file.</summary>
        public static string EmbassyShellPathFor(EmpireBuildingKind kind, bool reduceMotion) =>
            reduceMotion ? EmbassyShellReducedResourcePath : EmbassyShellNormalResourcePath;

        /// <summary>Exposed for tests: the sprite name currently on the detail surface (null when it falls back to a flat colour).</summary>
        public string SurfaceSpriteNameForTests => _canvasObj != null
            ? (_canvasObj.transform.Find("DetailPanel/Shell")?.GetComponent<Image>()?.sprite?.name
               ?? _canvasObj.transform.Find("DetailPanel")?.GetComponent<Image>()?.sprite?.name)
            : null;

        /// <summary>CR-504: <see cref="SurfaceCropArt"/> is measured on the 1920x1080 composition, but the shell texture may be smaller (the MT-119 budget caps Empire textures at 1024x576). The crop in sprite space (bottom-left origin) for a texture of any size: scaled by the texture's own width and height over 1920x1080 and clamped inside the texture, so Sprite.Create can never be handed a rect outside it.</summary>
        public static Rect SurfaceCropRect(int texWidth, int texHeight)
        {
            float sx = texWidth / 1920f, sy = texHeight / 1080f;
            float x = Mathf.Clamp(SurfaceCropArt.x * sx, 0f, Mathf.Max(0f, texWidth - 1f));
            float w = Mathf.Clamp(SurfaceCropArt.width * sx, 1f, texWidth - x);
            float h = Mathf.Clamp(SurfaceCropArt.height * sy, 1f, texHeight);
            float bottom = Mathf.Clamp(texHeight - (SurfaceCropArt.y * sy + h), 0f, texHeight - h);
            return new Rect(x, bottom, w, h);
        }

        private static Sprite _surfaceSprite;
        private static Sprite _surfaceSource;
        /// <summary>The detail-column crop of the approved shell texture (same texture, no new art).</summary>
        private static Sprite SurfaceSprite(Sprite shell)
        {
            if (_surfaceSprite != null && _surfaceSource == shell) return _surfaceSprite;
            Texture2D tex = shell.texture;
            _surfaceSprite = Sprite.Create(tex, SurfaceCropRect(tex.width, tex.height), new Vector2(0.5f, 0.5f), shell.pixelsPerUnit);
            _surfaceSprite.name = shell.name + "_detail_surface";
            _surfaceSource = shell;
            return _surfaceSprite;
        }

        private sealed class OutsidePanelDismiss : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
        {
            private RectTransform _panel;
            private Action _dismiss;

            public void Configure(RectTransform panel, Action dismiss)
            {
                _panel = panel;
                _dismiss = dismiss;
            }

            public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
            {
                if (_panel != null && RectTransformUtility.RectangleContainsScreenPoint(_panel, eventData.position, eventData.pressEventCamera))
                    return;
                _dismiss?.Invoke();
            }
        }

        /// <summary>Resource paths (no extension) for kinds that have a real isometric render.
        /// Kinds not in this map render with text only - no placeholder image is shown.</summary>
        private static readonly System.Collections.Generic.Dictionary<EmpireBuildingKind, string> ArtResourcePaths =
            new System.Collections.Generic.Dictionary<EmpireBuildingKind, string>
            {
                { EmpireBuildingKind.Storage, "UI/EmpireBuildingDetailV1/Buildings/storage_isometric_v1" },
                { EmpireBuildingKind.TrainingGrounds, "UI/EmpireBuildingDetailV1/Buildings/training_grounds_isometric_v1" },
                { EmpireBuildingKind.Quarry, "UI/EmpireBuildingDetailV1/Buildings/quarry_isometric_v1" },
                { EmpireBuildingKind.Academy, "UI/EmpireBuildingDetailV1/Buildings/academy_isometric_v1" },
                { EmpireBuildingKind.TreeOfKnowledge, "UI/EmpireBuildingDetailV1/Buildings/tree_of_knowledge_isometric_v1" },
            };

        public bool HasArtForTests(EmpireBuildingKind kind) => ArtResourcePaths.ContainsKey(kind);

        /// <summary>Shared with EmpirePresenter's structure-strip tiles so the same 5 real isometric
        /// renders show up as thumbnails at the entry point, not just inside this detail popup -
        /// single source of truth for the path map, no duplicated dictionary.</summary>
        public static string ArtResourcePathFor(EmpireBuildingKind kind) =>
            ArtResourcePaths.TryGetValue(kind, out string path) ? path : null;

        private static void AddPlate(Transform panel, string name, Rect art)
        {
            GameObject plate = new GameObject(name, typeof(RectTransform), typeof(Image));
            plate.transform.SetParent(panel, false);
            Image image = plate.GetComponent<Image>();
            image.color = PlateColor;
            image.raycastTarget = false;
            SetArtRect(image.rectTransform, new Rect(art.x - PlateMarginX, art.y - PlateMarginY, art.width + 2f * PlateMarginX, art.height + 2f * PlateMarginY));
        }

        /// <summary>Empire_Building_Detail_State_Assets_2026-09-23: a non-raycast state atmosphere
        /// overlay, positioned over the same art-space rect as the runtime region it accents. Reduced
        /// Motion selects the "_ReducedMotion_Static" sibling (same geometry/alpha/pivot/PPU, motion
        /// only). No-op (adds no GameObject) when neither variant is imported, so a missing asset
        /// never leaves a stray empty Image behind.</summary>
        private static void AddStateOverlay(Transform panel, string name, EmpireDetailAtmosphere state, Rect art)
        {
            Sprite sprite = EmpireStateArtSet.ResolveAtmosphereSprite(
                state, MotionPolicy.ReduceMotion, Resources.Load<Sprite>);
            if (sprite == null) return;

            GameObject overlay = new GameObject(name, typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(panel, false);
            Image image = overlay.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = false;
            image.raycastTarget = false;
            SetArtRect(image.rectTransform, art);
        }

        private static Text AddText(Transform panel, string name, string content, UITextRole role, TextAnchor anchor,
            Color color, int fontSize, Rect art, bool bold = false)
        {
            Text text = UISharedFoundation.CreateText(panel, name, content, role, anchor, color, true, new Vector2(art.width, art.height));
            text.fontSize = fontSize;
            if (bold) text.fontStyle = FontStyle.Bold;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            // Shrink-to-fit inside the well (never clip mid-sentence): fontSize stays the ceiling.
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 18;
            text.resizeTextMaxSize = fontSize;
            text.raycastTarget = false;
            SetArtRect(text.rectTransform, art);
            return text;
        }

        /// <summary>A control that IS the shell's own baked button: a transparent hit region with no label and no
        /// second visual, so there is exactly one button on screen and one place to tap.</summary>
        private static Button AddHitRegion(Transform panel, string name, Rect art, Action onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(panel, false);
            Image image = go.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            Button button = go.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick?.Invoke());
            SetArtRect(image.rectTransform, art);
            TouchTarget.Expand(image);      // CR-752: the building sheet's hit regions (Return, Upgrade) reach 88
            return button;
        }

        private void BuildBody(Transform panel, bool shellBound)
        {
            EmpireBuildingDefinition def = EmpireBuildingRoster.Get(_kind);
            PlayerProfile profile = SaveManager.SaveData;

            // 1. Plates over the baked placeholders (only when the approved shell is what is actually drawn).
            if (shellBound)
            {
                for (int i = 0; i < PlaceholderPlatesArt.Length; i++)
                    AddPlate(panel, "ShellMask_" + i, PlaceholderPlatesArt[i]);
                if (!def.HasUpgradeLadder)
                    AddPlate(panel, "ShellMask_Upgrade", new Rect(915f, 578f, 570f, 84f)); // no ladder: no inert baked button
            }

            // 2. No model well in the popup: the building artwork is the Empire screen's own well, so the popup is one detail surface.

            // 2b. State atmosphere overlays (Empire_Building_Detail_State_Assets_2026-09-23) - non-
            // raycast, above the shell/art laid down in steps 1-2 and below the runtime copy/actions
            // added in steps 3-5, exactly the layering the handoff specifies. Materials Cost sits
            // behind the cost row whenever a real cost is shown; Upgrade sits behind the primary
            // action only when it is the state-valid action (a building with no ladder shows no
            // inert Upgrade button, so no Upgrade atmosphere either).
            AddStateOverlay(panel, "StateAtmosphere_MaterialsCost", EmpireDetailAtmosphere.MaterialsCost, CostArt);
            if (def.HasUpgradeLadder)
                AddStateOverlay(panel, "StateAtmosphere_Upgrade", EmpireDetailAtmosphere.Upgrade, UpgradeHitArt);

            // 3. Runtime data over the covered placeholders.
            Color ivory = new Color(0.95f, 0.9f, 0.79f);
            AddText(panel, "BuildingName", def.DisplayName.ToUpperInvariant(), UITextRole.Display, TextAnchor.MiddleLeft,
                new Color(0.96f, 0.92f, 0.80f), 36, NameArt, bold: true);
            string level = PlayerCopy(EmpireBuildingDetailCopy.FormatLevelLine(_kind, profile));
            string purpose = PlayerCopy(EmpireBuildingDetailCopy.FormatPurposeLine(_kind));
            string current = PlayerCopy(EmpireBuildingDetailCopy.FormatCurrentBenefit(_kind, profile));
            string next = PlayerCopy(EmpireBuildingDetailCopy.FormatNextBenefit(_kind, profile));
            string cost = PlayerCopy(EmpireBuildingDetailCopy.FormatUpgradeCostLine(_kind, profile));
            string duration = DurationWords(DurationValue(EmpireBuildingDetailCopy.FormatDurationLine(profile, _kind)));
            string prerequisite = PlayerCopy(EmpireBuildingDetailCopy.FormatPrerequisiteLine(_kind, profile));
            AddText(panel, "BuildingLevel", string.IsNullOrWhiteSpace(level) ? "-" : level, UITextRole.Body,
                TextAnchor.MiddleLeft, new Color(0.75f, 0.88f, 0.7f), 24, LevelArt, bold: true);
            AddText(panel, "BuildingPurpose", string.IsNullOrWhiteSpace(purpose) ? "-" : purpose, UITextRole.Body, TextAnchor.UpperLeft,
                new Color(0.85f, 0.82f, 0.72f), 20, PurposeArt);
            AddText(panel, "CurrentBenefit", string.IsNullOrWhiteSpace(current) ? "-" : current, UITextRole.Body,
                TextAnchor.UpperLeft, new Color(0.92f, 0.88f, 0.78f), 18, CurrentBenefitArt);
            AddText(panel, "NextBenefit", string.IsNullOrWhiteSpace(next) ? "-" : next, UITextRole.Body,
                TextAnchor.UpperLeft, new Color(0.7f, 0.85f, 0.68f), 18, NextBenefitArt);
            AddText(panel, "UpgradeCost", string.IsNullOrWhiteSpace(cost) ? "-" : cost, UITextRole.Body,
                TextAnchor.MiddleCenter, new Color(0.95f, 0.86f, 0.55f), 24, CostArt, bold: true);
            AddText(panel, "Duration", string.IsNullOrWhiteSpace(duration) ? "-" : duration, UITextRole.Body,
                TextAnchor.MiddleCenter, new Color(0.9f, 0.86f, 0.7f), 26, DurationArt, bold: true);
            // Prerequisites row (existing upgrade rules only; empty for buildings with no prerequisite data).
            AddText(panel, "Prerequisites", string.IsNullOrWhiteSpace(prerequisite) ? "-" : prerequisite, UITextRole.Body,
                TextAnchor.MiddleLeft, new Color(0.92f, 0.88f, 0.78f), 22, PrerequisiteArt);

            // 4. ONE footer line (it used to be printed twice: as the variant framing and again as the status).
            _footerText = AddText(panel, "VariantFraming", PlayerCopy(EmpireBuildingDetailCopy.FormatVariantFraming(_kind)),
                UITextRole.Body, TextAnchor.MiddleCenter, ivory, 28, FooterTextArt);
            _statusText = _footerText;

            // 5. Controls: the shell's own X / VIEW REQUIREMENTS / UPGRADE art, made tappable - no labels, no duplicates.
            AddHitRegion(panel, "Btn_Return", CloseHitArt, Close);
            AddHitRegion(panel, "Btn_ViewRequirements", RequirementsHitArt,
                () => SetStatus(EmpireCastleInterlock.PlayerStatus));
            Button upgrade = AddHitRegion(panel, "Btn_Upgrade", UpgradeHitArt, () => OnUpgradePressed());
            _upgradeButtonRoot = upgrade.gameObject;
            _upgradeButtonRoot.SetActive(def.HasUpgradeLadder && UpgradeIsWired(_kind));
            BuildFunctionBar(panel, profile);      // P2602
        }

        // ----- Embassy composition: everything below is in 1920x1080 canvas px (left, top, width, height) over the approved shell's
        // dark detail panel. Wells are faint plates; all text wraps / shrinks to fit its own well.
        private static void SetPx(RectTransform rect, float x, float y, float w, float h) =>
            SetNorm(rect, x / 1920f, 1f - (y + h) / 1080f, (x + w) / 1920f, 1f - y / 1080f);

        /// <summary>D51: every building with an upgrade ladder shows its UPGRADE action (D43 hid it on the Materials-only buildings).</summary>
        public static bool UpgradeIsWired(EmpireBuildingKind kind) => EmpireBuildingRoster.Get(kind).HasUpgradeLadder;

        // ---- CR-22 (D51): the upgrade panel of KIT_EMPIRE_STATES_V1 (Empire_UpgradePanel_SAMPLE). Every building shows its Current Effect, Next Effect, Status,
        // Gold / Materials cost (the Gold row is hidden when the cost is zero), Requirements, Duration and an UPGRADE (or CLAIM) plate, all driven by the same
        // EmpireUpgradeQuote and EmpireConstructionService the Empire screen uses. Coordinates are 1920x1080 canvas px (left, top, width, height).
        private const string StatesKit = "UI/EmpireStatesKit/";
        public const string KitShellPath = StatesKit + "ES_Upgrade_Shell_StoneGreen";
        private static readonly Color KitIvory = new Color(0.95f, 0.92f, 0.82f);
        private float _nextLiveRefresh;

        /// <summary>P2483: the height a text needs when wrapped in <paramref name="width"/> at <paramref name="fontSize"/> (the Cinzel bold face the kit uses).</summary>
        private static float MeasuredHeight(string content, int fontSize, float width)
        {
            Font f = HomeArtBoundLayout.CinzelBold();
            if (f == null || string.IsNullOrEmpty(content)) { int perLine = Mathf.Max(1, Mathf.FloorToInt(width / (0.6f * fontSize))); return Mathf.Ceil(Mathf.Max(1, (content ?? string.Empty).Length) / (float)perLine) * fontSize * 1.25f + 6f; }      // no face loaded: a safe estimate
            var gen = new TextGenerator();
            var settings = new TextGenerationSettings { font = f, fontSize = fontSize, fontStyle = FontStyle.Bold, lineSpacing = 1f, richText = false, scaleFactor = 1f, textAnchor = TextAnchor.UpperLeft, horizontalOverflow = HorizontalWrapMode.Wrap, verticalOverflow = VerticalWrapMode.Overflow, generationExtents = new Vector2(Mathf.Max(1f, width), 0f), pivot = new Vector2(0.5f, 0.5f), generateOutOfBounds = false, resizeTextForBestFit = false };
            return gen.GetPreferredHeight(content, settings) + 6f;
        }

        /// <summary>P2483: the height THIS text needs wrapped in its own rect at <paramref name="floorFont"/> (the Text's own measure, the one a layout or a test reads).</summary>
        private static float TextNeed(Text t, int floorFont)
        {
            bool best = t.resizeTextForBestFit; int size = t.fontSize;
            t.resizeTextForBestFit = false; t.fontSize = floorFont;
            float need = t.preferredHeight + 4f;
            t.resizeTextForBestFit = best; t.fontSize = size;
            return need;
        }

        /// <summary>P2483: grows a field's box (about its centre, never past <paramref name="maxHeight"/>) until its text fits at <paramref name="floorFont"/>; a box that is already tall enough is left alone.</summary>
        private static void GrowToFit(Text t, int floorFont, float maxHeight)
        {
            RectTransform rt = t.rectTransform; float need = Mathf.Min(maxHeight, TextNeed(t, floorFont));
            if (need > rt.rect.height) rt.sizeDelta = new Vector2(rt.sizeDelta.x, rt.sizeDelta.y + (need - rt.rect.height));
        }

        private static Text KitText(Transform parent, string name, string content, int size, Color color, TextAnchor anchor,
            float x, float y, float w, float h, bool cinzel = true)
        {
            Text t = UISharedFoundation.CreateText(parent, name, content, UITextRole.Body, anchor, color, true, new Vector2(w, h));
            t.fontSize = size;
            t.fontStyle = cinzel ? FontStyle.Bold : FontStyle.Normal;
            if (cinzel && HomeArtBoundLayout.CinzelBold() != null) { t.font = HomeArtBoundLayout.CinzelBold(); t.fontStyle = FontStyle.Normal; }      // P2660: Cinzel Bold is already bold: Bold on top synthesised a second, offset copy of every glyph (the echo behind CURRENT:)
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Min(22, size);
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(t);
            SetPx(t.rectTransform, x, y, w, h);
            return t;
        }

        /// <summary>The Status panel copy for one building: the running project (with its remaining time), a ready build, the real block reason, or "ready".</summary>
        public static string StatusLine(PlayerProfile profile, EmpireBuildingKind kind, long nowUtcMs)
        {
            EmpireBuildingDefinition def = EmpireBuildingRoster.Get(kind);
            if (!def.HasUpgradeLadder) return MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.flat_building", "No upgrades: a flat building.");
            if (profile == null) return string.Empty;
            EmpireBuildingPlateState state = EmpireBuildingPlateStates.Resolve(profile, kind);
            EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, kind);
            switch (state)
            {
                case EmpireBuildingPlateState.Construction:
                {
                    int left = EmpireBuildingPlateStates.SecondsRemaining(profile, kind, nowUtcMs);
                    return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailpresenter.building_left", "Building Level {0}: {1} left.", EmpireConstructionSlots.ForBuilding(profile, EmpireBuildingIdMap.IdOf(kind)).targetLevel, EmpireConstructionTimer.FormatDuration(left));
                }
                case EmpireBuildingPlateState.ReadyToCollect:
                    return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailpresenter.built_collect", "Level {0} is built. Collect it.", EmpireConstructionSlots.ForBuilding(profile, EmpireBuildingIdMap.IdOf(kind)).targetLevel);
                case EmpireBuildingPlateState.MaxLevel:
                    return StringTable.T("empirebuildingdetailpresenter.max_level_reached", "Max level reached.");
                case EmpireBuildingPlateState.UpgradeAvailable:
                    return MyriadOfDragons.UI.StringTable.F("empirebuildingdetailpresenter.ready_levels", "Ready: Level {0} to {1}.", quote.CurrentLevel, quote.TargetLevel);
                default:
                    return quote.BlockedMessage(profile.castleLevel);
            }
        }

        /// <summary>CR-57 (UX75 EmpireBuildingSideSheet): the building detail as a side-sheet over its own scene (see <see cref="BuildWindowArt"/>). Right column, top to bottom:
        /// name + level plate, Current effect, Next effect, Gold / Materials cost, Requirements, Duration, Status, UPGRADE (or COLLECT). Every number and line is runtime data; the
        /// painting's labels are samples. The old three-column stone shell is no longer drawn.</summary>
        // ---- CR-162 / CR-167: the side sheet is EmpireBuildingSheet3DV1 only (the green ES_Upgrade_* 2D kit is no longer drawn) ----
        private const string SheetRoot = "UI/EmpireBuildingSheet3DV1/pieces/", SheetFields = "UI/plate_text_fields_empirebuildingsheet3dv1";
        private static Sprite SheetSprite(string piece) => EmpireSpriteLoader.Load(SheetRoot + piece);

        private static Image SheetImage(Transform parent, string name, string piece, float x, float y, float w, float h, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = SheetSprite(piece); img.preserveAspect = false; img.raycastTarget = raycast; img.enabled = img.sprite != null;
            SetPx(img.rectTransform, x, y, w, h);
            return img;
        }

        /// <summary>Text in a measured field (fractions of the piece, top-left origin): best-fit between 18 px and <paramref name="size"/>, wrapped, never spilling.</summary>
        /// <summary>K-4: the share of the marble's inner width kept clear on each side of the sheet's text (the statues and torches stand there).</summary>
        public const float TextInsetFraction = 0.12f;

        /// <summary>Narrows a text's rectangle by <paramref name="fraction"/> of its width on each side (canvas units).</summary>
        private static void InsetX(Text t, float fraction)
        {
            RectTransform r = t.rectTransform; Vector2 sz = r.rect.size;
            float w = sz.x > 1f ? sz.x : Mathf.Abs((r.anchorMax.x - r.anchorMin.x) * 1920f);
            float d = w * fraction; r.offsetMin = new Vector2(r.offsetMin.x + d, r.offsetMin.y); r.offsetMax = new Vector2(r.offsetMax.x - d, r.offsetMax.y);
        }

        private static Text SheetField(Transform parent, string name, string text, int size, Color color, TextAnchor anchor, Rect piece, string pieceName, string field)
        {
            PlateField f = PlateTextField.Load(pieceName, field, SheetFields);
            float x = piece.x + f.x0 * piece.width, y = piece.y + f.y0 * piece.height, w = (f.x1 - f.x0) * piece.width, h = (f.y1 - f.y0) * piece.height;
            Text t = KitText(parent, name, text, size, color, anchor, x, y, w, h);
            t.resizeTextMinSize = 18;
            return t;
        }

        private void BuildShellBody(Transform panel)
        {
            EmpireBuildingDefinition def = EmpireBuildingRoster.Get(_kind);
            PlayerProfile profile = EmpireDemoBuildings.ViewOf(SaveManager.SaveData);      // CR-142: one truthful state for every line below (the real profile in a real build)
            EmpireUpgradeQuote quote = profile != null ? EmpireUpgradeQuote.For(profile, _kind) : default;
            EmpireBuildingPlateState state = EmpireBuildingPlateStates.Resolve(profile, _kind);
            bool hasLadder = def.HasUpgradeLadder;
            bool upgradable = hasLadder && quote.Block != EmpireUpgradeBlock.NotYetAvailable;      // CR-417: no upgrade panel for a building whose ladder is not live yet
            bool ready = state == EmpireBuildingPlateState.ReadyToCollect;
            string nextBenefit = MyriadOfDragons.Metagame.ReleaseFlags.BuildingLaddersV2Enabled ? EmpireBuildingEffectLogic.NextEffect(_kind, profile) : PlayerCopy(EmpireBuildingDetailCopy.FormatNextEffect(_kind, profile));
            if (string.IsNullOrWhiteSpace(nextBenefit)) nextBenefit = StringTable.T("empirebuildingdetailpresenter.no_next_effect", "No next-level effect.");

            // The sheet (UX75): a stone side sheet on the right, about 31 percent of the width (603 of 1920); the 3D building stays big on the left.
            const float s = 1f, fx = 880f, fy = 92f, fw = 968f, fh = 860f;
            SheetImage(panel, "Shell", "Frame_SideSheet", fx, fy, fw, fh);      // "Shell" keeps the surface seam name (SurfaceSpriteNameForTests)
            // header: the eagle plate over the frame's own crest, the building name in its measured title field
            Rect headerRect = new Rect(930f, 105f, 850f, 110f);
            SheetImage(panel, "TitlePlate", "Header_BuildingName", headerRect.x, headerRect.y, headerRect.width, headerRect.height);
            Text nameText = SheetField(panel, "BuildingName", def.DisplayName.ToUpperInvariant(), 34, KitIvory, TextAnchor.MiddleCenter, headerRect, "Header_BuildingName", "title");
            nameText.rectTransform.anchoredPosition += new Vector2(0f, -16f);      // CR-171: below the wing crest, inside the blue field

            // the five fused rows, scaled to the marble panel (the frame's measured content field)
            PlateField content = PlateTextField.Load("Frame_SideSheet", "content", SheetFields);
            float cx = fx + content.x0 * fw, cw = (content.x1 - content.x0) * fw;
            float ss = Mathf.Min(0.66f, cw / 570f), sw = 570f * ss, sh = 706f * ss;
            Rect stack = new Rect(cx + (cw - sw) * 0.5f, headerRect.yMax + 8f, sw, sh);
            // CR-537 step 3 (UX75): the approved sheet has THREE rows (Level, Upgrade Cost, Effect). The kit's five-row stack is clipped to its first three rows; the time and the requirement moved out of the stack
            // (the time onto the UPGRADE button's line, the requirement into the status line under the stack).
            bool thirdChip = ready || (hasLadder && quote.Block != EmpireUpgradeBlock.MaxLevel);      // P2682: a building with no upgrade (or at max) has nothing for the third chip: it is not drawn empty
            Rect clip = new Rect(stack.x, stack.y, stack.width, stack.height * (thirdChip ? 0.62f : 0.42f));
            var clipGo = new GameObject("StackClip", typeof(RectTransform), typeof(RectMask2D));
            clipGo.transform.SetParent(panel, false);
            SetPx((RectTransform)clipGo.transform, clip.x, clip.y, clip.width, clip.height);
            Image stackImg = SheetImage(clipGo.transform, "Stack_Rows5", "Stack_Rows5", 0f, 0f, stack.width, stack.height);
            var sir = stackImg.rectTransform; sir.anchorMin = sir.anchorMax = sir.pivot = new Vector2(0f, 1f); sir.sizeDelta = new Vector2(stack.width, stack.height); sir.anchoredPosition = Vector2.zero;

            // Level / Upgrade Cost / Effect / Duration / Requirement: the real data (CR-142), one text per measured slot
            string levelValue = LevelLineFor(profile);
            { string lv = string.IsNullOrWhiteSpace(levelValue) ? "-" : System.Text.RegularExpressions.Regex.Replace(levelValue, @"\s+(\d+)$", " $1");      // P2651/P2658: a clear space before the number (the digit 1 read as LEVEL1)
              Text lvText = SheetField(panel, "BuildingLevel", lv, 24, KitIvory, TextAnchor.MiddleCenter, stack, "Stack_Rows5", "level_label"); lvText.resizeTextMinSize = 16; lvText.resizeTextMaxSize = 22; InsetX(lvText, 0.07f); }
            // CR-171: cost and balance as two clear parts: [gold icon] cost / have and [materials icon] cost / have, from the real quote and profile (red when short)
            if (!hasLadder || quote.Block == EmpireUpgradeBlock.MaxLevel || (quote.Block == EmpireUpgradeBlock.NotYetAvailable && quote.GoldCost <= 0 && quote.MaterialsCost <= 0))      // P2530: a requirement-blocked upgrade still shows its price in the pill (it showed a dash)
                SheetField(panel, "UpgradeCost", !hasLadder ? MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.not_upgradable", "NOT UPGRADABLE") : quote.Block == EmpireUpgradeBlock.MaxLevel ? MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.cost_max_level", "MAX LEVEL") : hasLadder && quote.Block == EmpireUpgradeBlock.NotYetAvailable ? StringTable.T("empirebuildingdetailpresenter.cost_soon", "SOON") : "-", 24, KitIvory, TextAnchor.MiddleCenter, stack, "Stack_Rows5", "upgrade_cost_label");
            else
            {
                PlateField cf2 = PlateTextField.Load("Stack_Rows5", "upgrade_cost_label", SheetFields);
                float cx0 = stack.x + cf2.x0 * stack.width, cy0 = stack.y + cf2.y0 * stack.height, cw0 = (cf2.x1 - cf2.x0) * stack.width, ch0 = (cf2.y1 - cf2.y0) * stack.height;
                long goldHave = profile != null ? profile.gold : 0, matHave = profile != null ? profile.constructionMaterials : 0;
                bool showGold = quote.GoldCost > 0;
                float partW = showGold ? cw0 * 0.5f : cw0;
                int part = 0;
                void CostPart(string name, CurrencyKind kind, long need, long have)
                {
                    float px = cx0 + part * partW;
                    Sprite ic = CurrencyIcons.Get(kind, 32f);
                    if (ic != null)
                    {
                        var ig = new GameObject("Icon_" + name, typeof(RectTransform), typeof(Image)); ig.transform.SetParent(panel, false);
                        SetPx((RectTransform)ig.transform, px + 4f, cy0 + (ch0 - 28f) * 0.5f, 28f, 28f);
                        Image ii = ig.GetComponent<Image>(); ii.sprite = ic; ii.preserveAspect = true; ii.raycastTarget = false;
                    }
                    Text ct = KitText(panel, name, WalletFormat.Number((int)need), 22, have < need ? new Color(0.95f, 0.55f, 0.45f) : KitIvory, TextAnchor.MiddleLeft, px + 36f, cy0, partW - 38f, ch0);
                    ct.resizeTextForBestFit = true; ct.resizeTextMinSize = 18; ct.resizeTextMaxSize = 20; ct.horizontalOverflow = HorizontalWrapMode.Wrap; ct.verticalOverflow = VerticalWrapMode.Truncate;
                    part++;
                }
                if (showGold) CostPart("CostGold", CurrencyKind.Gold, quote.GoldCost, goldHave);
                CostPart("CostMaterials", CurrencyKind.Materials, quote.MaterialsCost, matHave);
            }
            string effectValue = MyriadOfDragons.Metagame.ReleaseFlags.BuildingLaddersV2Enabled
                ? EmpireBuildingEffectLogic.CurrentEffect(_kind, profile)
                : EmpireCopyD112.CurrentEffect(_kind) ?? PlayerCopy(EmpireBuildingDetailCopy.FormatCurrentBenefit(_kind, profile));
            if (string.IsNullOrWhiteSpace(effectValue)) effectValue = "-";
            Text effectText = SheetField(panel, "CurrentBenefit", effectValue, 22, KitIvory, TextAnchor.MiddleCenter, stack, "Stack_Rows5", "effect_label");
            effectText.resizeTextForBestFit = false;
            effectText.fontSize = Mathf.Clamp(22 - Mathf.Max(0, effectValue.Length - 24) / 3, 12, 22);
            effectText.horizontalOverflow = HorizontalWrapMode.Wrap; effectText.verticalOverflow = VerticalWrapMode.Truncate; effectText.resizeTextForBestFit = true; effectText.resizeTextMinSize = 16; effectText.resizeTextMaxSize = 22;
            GrowToFit(effectText, 14, 96f);
            InsetX(effectText, TextInsetFraction);      // One truthful effect line, held clear of the row's icon and marble edge.
            effectText.gameObject.SetActive(false);
            Text currentPanelText = KitText(panel, "CurrentEffectValue", StringTable.F("empirebuildingdetailpresenter.current_effect", "CURRENT: {0}", effectValue), 24, KitIvory, TextAnchor.MiddleLeft, 1140f, 514f, 490f, 58f);      // P2660: the frame art's chalice ornament hangs under the third pill down to y 508: the "ghost" behind CURRENT: was that art, not the text      // P2530: inside the dark marble interior (x 1120..1635), under the three pills; it ran from x930 across the frame ornaments
            currentPanelText.resizeTextForBestFit = true; currentPanelText.resizeTextMinSize = 22; currentPanelText.resizeTextMaxSize = 26;      /* P2534: 22 px floor = 14 px on the owner window (1257) */ currentPanelText.horizontalOverflow = HorizontalWrapMode.Wrap; currentPanelText.verticalOverflow = VerticalWrapMode.Truncate;
            string nextLine = StringTable.F("empirebuildingdetailpresenter.next_effect", "NEXT: {0}", nextBenefit);
            { int colon = nextBenefit.IndexOf(": ", System.StringComparison.Ordinal); string nextBody = colon > 0 && nextBenefit.StartsWith("Level", System.StringComparison.OrdinalIgnoreCase) ? nextBenefit.Substring(colon + 2).Trim() : null;      // P2651: the next level gives the same numbers: say so once instead of printing the same line twice
              if (nextBody != null && string.Equals(nextBody, effectValue.Trim(), System.StringComparison.OrdinalIgnoreCase)) nextLine = StringTable.F("empirebuildingdetailpresenter.next_no_change", "NEXT: no change at {0}", nextBenefit.Substring(0, colon)); }
            Text nextPanelText = KitText(panel, "NextEffectValue", nextLine, 24, new Color(0.72f, 0.88f, 0.70f), TextAnchor.MiddleLeft, 1140f, 574f, 490f, 62f);      // P2530: the NEXT box under CURRENT, inside the interior
            bool nextSameForHide = false;
            { int c2 = nextBenefit.IndexOf(": ", System.StringComparison.Ordinal);      // P2682: "no change" tells the player nothing: say the real next-level effect, or nothing
              if (c2 > 5 && nextBenefit.StartsWith("Level", System.StringComparison.OrdinalIgnoreCase))
              { string body2 = nextBenefit.Substring(c2 + 2).Trim();
                if (string.Equals(body2, effectValue.Trim(), System.StringComparison.OrdinalIgnoreCase)) nextSameForHide = true;
                else nextPanelText.text = StringTable.F("empirebuildingdetailpresenter.next_effect_level", "NEXT (LEVEL {0}): {1}", nextBenefit.Substring(5, c2 - 5).Trim(), body2); } }
            nextPanelText.resizeTextForBestFit = true; nextPanelText.resizeTextMinSize = 22; nextPanelText.resizeTextMaxSize = 26;      /* P2534: 22 px floor = 14 px on the owner window (1257) */ nextPanelText.horizontalOverflow = HorizontalWrapMode.Wrap; nextPanelText.verticalOverflow = VerticalWrapMode.Truncate;
            { EmpireBuildingDefinition d634 = EmpireBuildingRoster.Get(_kind); bool noNext = d634 == null || !d634.HasUpgradeLadder || !hasLadder || quote.Block == EmpireUpgradeBlock.MaxLevel; if (noNext || nextSameForHide) nextPanelText.gameObject.SetActive(false); }      // P2634: a building with no next level says its benefit once (CURRENT), not a second NEXT line
            foreach (Text shared in new[] { currentPanelText, nextPanelText })      // P2658: CURRENT and NEXT share one style: size 24 (fits to 20), left edge x 1140, width 490, no ghost shadow behind the first word
            {
                shared.resizeTextMinSize = 20; shared.resizeTextMaxSize = 24; shared.alignment = TextAnchor.MiddleLeft;
                foreach (Shadow ghost in shared.GetComponents<Shadow>()) UnityEngine.Object.DestroyImmediate(ghost);
            }
            Text durationText = SheetField(panel, "Duration", ready ? MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.ready", "READY") : DurationWords(DurationValue(EmpireBuildingDetailCopy.FormatDurationLine(profile, _kind))), 24, KitIvory, TextAnchor.MiddleCenter, stack, "Stack_Rows5", "effect_label");
            if (!hasLadder || quote.Block == EmpireUpgradeBlock.MaxLevel) durationText.text = string.Empty;      // P2658: the cost pill says MAX LEVEL once; no second MAX / dash
            durationText.gameObject.SetActive(true);      // P2530: the third pill (book icon) was an empty plate: it now carries the upgrade time
            string prereq = PlayerCopy(EmpireBuildingDetailCopy.FormatPrerequisiteLine(_kind, profile));
            if (hasLadder && quote.Requirement != null) prereq = quote.Requirement;
            Text reqText = SheetField(panel, "Prerequisites", string.IsNullOrEmpty(prereq) ? StringTable.T("empirebuildingdetailpresenter.none", "None") : prereq, 22, KitIvory, TextAnchor.MiddleCenter, stack, "Stack_Rows5", "requirement_label");
            reqText.horizontalOverflow = HorizontalWrapMode.Wrap; reqText.verticalOverflow = VerticalWrapMode.Truncate; reqText.resizeTextForBestFit = true; reqText.resizeTextMinSize = 16; reqText.resizeTextMaxSize = 22;
            reqText.gameObject.SetActive(false);      // CR-537: UX75 has no requirement row; a block reason shows in the status line under the stack

            // below the stack, still on the marble: the next level's effect and ONE status line that is true
            float lineTop = clip.yMax + 8f, lineBottom = fy + content.y1 * fh - 70f;      // CR-171: stays inside the content rect, above the bottom crest
            float detailRowH = Mathf.Max(40f, (lineBottom - lineTop) / 3f);
            float tx = cx + cw * TextInsetFraction, tw = cw * (1f - 2f * TextInsetFraction);      // K-4: the text column inside the marble: x 12 to 88 percent of the inner width
            float nextH = nextBenefit.Length > 48 ? Mathf.Min(86f, lineBottom - lineTop - 80f) : detailRowH;
            nextH = Mathf.Max(nextH, MeasuredHeight(StringTable.F("empirebuildingdetailpresenter.next", "NEXT: {0}", nextBenefit), 16, tw));      // P2483: the NEXT line gets the height its text needs at the 16 px floor (it was 54 px for a text of 89)
            float remainingH = Mathf.Max(40f, (lineBottom - lineTop - nextH) * 0.5f);
            Text next = KitText(panel, "NextBenefit", StringTable.F("empirebuildingdetailpresenter.next", "NEXT: {0}", nextBenefit), 22, new Color(0.72f, 0.88f, 0.70f), TextAnchor.MiddleCenter, tx, lineTop, tw, nextH);
            next.resizeTextMinSize = 16; next.resizeTextForBestFit = true; next.resizeTextMaxSize = 22; next.horizontalOverflow = HorizontalWrapMode.Wrap; next.verticalOverflow = VerticalWrapMode.Truncate;
            next.gameObject.SetActive(false);      // P2525 (owner round 4, 02): the wide NextEffectValue box (x930 y420) is the ONE next-level line; this older centred copy printed it a second time over it
            { float needNext = TextNeed(next, 16); if (needNext > nextH) { nextH = needNext; next.rectTransform.sizeDelta = new Vector2(next.rectTransform.sizeDelta.x, nextH); } }      // P2483: the NEXT row takes the height its own text needs at the 16 px floor; the rows below start after it
            string prerequisiteText = string.IsNullOrEmpty(prereq) ? StringTable.T("empirebuildingdetailpresenter.none", "None") : prereq;
            if (hasLadder && !string.IsNullOrEmpty(quote.RequirementBody)) prerequisiteText = quote.RequirementBody;      // P2628: the localised body, no English "Requires" to strip      // P2525: the label already says REQUIRES: (the screen read "REQUIRES: Requires Castle Lv 2")
            Text prerequisiteRow = KitText(panel, "PrerequisiteRow", StringTable.F("empirebuildingdetailpresenter.requires", "REQUIRES: {0}", prerequisiteText), 18, KitIvory, TextAnchor.MiddleCenter, tx, lineTop + nextH, tw, remainingH);
            prerequisiteRow.resizeTextForBestFit = true; prerequisiteRow.resizeTextMinSize = 20; prerequisiteRow.resizeTextMaxSize = 22; prerequisiteRow.horizontalOverflow = HorizontalWrapMode.Wrap; prerequisiteRow.verticalOverflow = VerticalWrapMode.Truncate;
            prerequisiteRow.alignment = TextAnchor.MiddleLeft; SetPx(prerequisiteRow.rectTransform, 1140f, 644f, 490f, 38f);      // P2658: REQUIRES has the same left edge and y on every panel
            foreach (Shadow ghost in prerequisiteRow.GetComponents<Shadow>()) UnityEngine.Object.DestroyImmediate(ghost);
            Text status = KitText(panel, "VariantFraming", state == EmpireBuildingPlateState.UpgradeAvailable ? string.Empty : StatusAndFraming(profile), 22, KitIvory, TextAnchor.MiddleCenter, tx, lineTop + nextH + remainingH, tw, remainingH);
            status.resizeTextForBestFit = true; status.resizeTextMinSize = 16; status.resizeTextMaxSize = 22; status.horizontalOverflow = HorizontalWrapMode.Wrap; status.verticalOverflow = VerticalWrapMode.Truncate;
            status.alignment = TextAnchor.MiddleLeft; SetPx(status.rectTransform, 1140f, 688f, 490f, 44f); status.resizeTextMaxSize = 22;      // P2658: the status ends at y 734, 22 px above the function button (y 756)
            foreach (Shadow ghost in status.GetComponents<Shadow>()) UnityEngine.Object.DestroyImmediate(ghost);
            _footerText = status;
            _statusText = _footerText;

            // Action: UPGRADE (or COLLECT when the build is ready) on the kit button below the sheet: Normal / Pressed / Disabled sprites, the label in its measured field
            bool canStart = hasLadder && quote.Startable;
            string main = ready ? MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.collect", "COLLECT") : MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.upgrade", "UPGRADE");
            string sub = ready ? MyriadOfDragons.UI.StringTable.F("empirebuildingdetailpresenter.level_n", "Level {0}", EmpireConstructionSlots.ForBuilding(profile, EmpireBuildingIdMap.IdOf(_kind))?.targetLevel)
                : !hasLadder ? MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.not_upgradable", "NOT UPGRADABLE")
                : canStart ? MyriadOfDragons.UI.StringTable.F("empirebuildingdetailpresenter.lv_to_lv", "Lv {0} > Lv {1}", quote.CurrentLevel, quote.TargetLevel) + (string.IsNullOrEmpty(DurationWords(DurationValue(EmpireBuildingDetailCopy.FormatDurationLine(profile, _kind)))) ? string.Empty : "   " + DurationWords(DurationValue(EmpireBuildingDetailCopy.FormatDurationLine(profile, _kind)))) : quote.ButtonLabel();
            const float bw = 520f, bh = 76f, bx = 1110f;
            float by = 820f;
            var go = new GameObject(ready ? "Btn_Claim" : "Btn_Upgrade", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(panel, false);
            Image actionImg = go.GetComponent<Image>();
            actionImg.sprite = SheetSprite("Button_Upgrade_Clear_Normal"); actionImg.preserveAspect = false; actionImg.raycastTarget = true;
            SetPx(actionImg.rectTransform, bx, by, bw, bh);
            Button action = go.GetComponent<Button>(); TouchTarget.Expand(actionImg);      // CR-752
            action.targetGraphic = actionImg;
            action.transition = Selectable.Transition.SpriteSwap;
            action.spriteState = new SpriteState { pressedSprite = SheetSprite("Button_Upgrade_Clear_Pressed"), highlightedSprite = SheetSprite("Button_Upgrade_Clear_Normal"), selectedSprite = SheetSprite("Button_Upgrade_Clear_Normal"), disabledSprite = SheetSprite("Button_Upgrade_Clear_Disabled") };
            action.onClick.AddListener(() => { if (ready) OnClaimPressed(); else OnUpgradePressed(); });
            if (!ready && hasLadder && quote.Block == EmpireUpgradeBlock.NotYetAvailable) action.interactable = false;      // CR-83: disabled
            PlateField lf = PlateTextField.Load("Button_Upgrade_Clear_Normal", "label", SheetFields);
            Text mainText = KitText(panel, "ActionLabel", main, 30, KitIvory, TextAnchor.MiddleCenter, bx + lf.x0 * bw, by + lf.y0 * bh, (lf.x1 - lf.x0) * bw, (lf.y1 - lf.y0) * bh);      // a sibling above the button (its rect is in canvas px)
            mainText.resizeTextMinSize = 18;
            Text subText = KitText(panel, "Sub", sub, 20, new Color(0.9f, 0.88f, 0.78f), TextAnchor.MiddleCenter, bx, by + bh + 2f, bw, 30f);
            subText.resizeTextMinSize = 18;
            _upgradeButtonRoot = go;
            _upgradeButtonRoot.SetActive(upgradable || (hasLadder && ready));
            mainText.gameObject.SetActive(upgradable || (hasLadder && ready)); subText.gameObject.SetActive(upgradable || (hasLadder && ready));
            BuildFunctionButtons(panel, profile, bx, by, bw);

            // the sheet's own close button (Btn_Return for the callers and tests that look it up)
            var close = new GameObject("Btn_Return", typeof(RectTransform), typeof(Image), typeof(Button));
            close.transform.SetParent(panel, false);
            Image ci = close.GetComponent<Image>(); ci.sprite = SheetSprite("Close_Button"); ci.preserveAspect = true; ci.raycastTarget = true;
            SetPx(ci.rectTransform, fx + fw - 74f, fy + 18f, 64f, 62f);
            Button cb = close.GetComponent<Button>(); cb.targetGraphic = ci; cb.onClick.AddListener(Close); TouchTarget.Expand(ci);      // CR-752
        }

        /// <summary>P2602: the building's FUNCTION buttons, stacked above UPGRADE without overlap (each 440 x 52, 10 px apart, 12 px above the action button): Quarry CLAIM, Academy RESEARCH, Castle AVATAR, Barracks DECK, Gate CAMPAIGN,
        /// Training Grounds TRAIN, Embassy HELP, Tree of Knowledge EVOLVE, Prison SKILLS, Guild Hall GUILD. Storage has no button (its stock is shown in the detail rows).</summary>
        private void BuildFunctionButtons(Transform panel, PlayerProfile profile, float bx, float by, float bw)
        {
            var list = FunctionItems(profile);
            BuildFunctionStack(panel, list, bx, by, bw);
        }

        /// <summary>P2602: the shell-bound sheet has one empty blue bar above UPGRADE (canvas px 1160, 759, 425 x 46): the building's one function sits on it.</summary>
        private void BuildFunctionBar(Transform panel, PlayerProfile profile)
        {
            var list = FunctionItems(profile); if (list.Count == 0) return;
            var item = list[0]; const float x = 1160f, y = 759f, w = 425f, h = 46f;
            var go = new GameObject(item.name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(panel, false);
            Image image = go.GetComponent<Image>(); image.color = new Color(0f, 0f, 0f, 0.003f); image.raycastTarget = true; SetPx(image.rectTransform, x, y, w, h);
            Button button = go.GetComponent<Button>(); button.targetGraphic = image; TouchTarget.Expand(image); button.interactable = item.enabled;
            button.onClick.AddListener(() => item.click());
            Text label = KitText(panel, item.name + "_Label", item.label, 24, item.enabled ? KitIvory : new Color(0.7f, 0.68f, 0.6f), TextAnchor.MiddleCenter, x + 50f, y - 6f, w - 100f, h + 12f);      // taller than the bar: a rect shorter than one line of text truncates it to nothing
            label.resizeTextMinSize = 18;
        }

        private System.Collections.Generic.List<(string name, string label, bool enabled, Action click)> FunctionItems(PlayerProfile profile)
        {
            var list = new System.Collections.Generic.List<(string name, string label, bool enabled, Action click)>();
            if (EmpireBuildingEffectLogic.IsQuarryClaimVisible(_kind, MyriadOfDragons.Metagame.ReleaseFlags.BuildingLaddersV2Enabled))
            {
                bool claimed = BuildingEffects.QuarryClaimedToday(profile, System.DateTime.UtcNow);
                int shown = claimed || profile == null ? 0 : Math.Max(0, BuildingEffects.Granted(profile, BuildingEffects.QuarryMaterialsPerDay(EmpireBuildingLevels.LevelOf(profile, EmpireBuildingKind.Quarry))) - Math.Max(0, profile.constructionMaterials));      // BLDFN: the button says how many Materials the claim pays
                list.Add(("Btn_QuarryClaim", claimed ? StringTable.T("empirebuildingdetailpresenter.claimed_today", "CLAIMED TODAY") : StringTable.F("empirebuildingdetailpresenter.claim_amount", "CLAIM +{0} MATERIALS", shown), !claimed, OnQuarryClaimPressed));
            }
            if (_kind == EmpireBuildingKind.Academy && MyriadOfDragons.Metagame.ReleaseFlags.ResearchSandboxEnabled)
                list.Add(("Btn_Research", StringTable.T("empirebuildingdetailpresenter.research", "RESEARCH"), true, () => EmpireResearchPresenter.Open(_canvasObj.transform, RebuildKeepingOwner)));
            switch (_kind)
            {
                case EmpireBuildingKind.Castle: list.Add(("Btn_Fn_Avatar", StringTable.T("empirebuildingdetailpresenter.fn_avatar", "AVATAR"), true, () => OpenFeature("Avatar"))); break;
                case EmpireBuildingKind.Barracks: list.Add(("Btn_Fn_Deck", StringTable.T("empirebuildingdetailpresenter.fn_deck", "DECK"), true, () => OpenFeature("Deck"))); break;
                case EmpireBuildingKind.Gate: list.Add(("Btn_Fn_Campaign", StringTable.T("empirebuildingdetailpresenter.fn_campaign", "CAMPAIGN"), true, () => OpenFeature("Campaign"))); break;
                case EmpireBuildingKind.TrainingGrounds: list.Add(("Btn_Fn_Train", StringTable.T("empirebuildingdetailpresenter.fn_train", "TRAIN"), true, () => TrainingGroundsPresenter.Open(_canvasObj.transform, RebuildKeepingOwner))); break;
                case EmpireBuildingKind.Embassy: list.Add(("Btn_EmbassyHelp", StringTable.T("empirebuildingdetailpresenter.embassy_help", "HELP"), true, () => GuildHallEntryPresenter.OpenEmbassyHelp(_canvasObj.transform))); break;
                case EmpireBuildingKind.TreeOfKnowledge: list.Add(("Btn_Fn_Evolve", StringTable.T("empirebuildingdetailpresenter.fn_evolve", "EVOLVE"), true, () => OpenFeature("Evolve"))); break;
                case EmpireBuildingKind.Prison: list.Add(("Btn_Fn_Skills", StringTable.T("empirebuildingdetailpresenter.fn_skills", "SKILLS"), true, () => OpenFeature("Skills"))); break;
                case EmpireBuildingKind.GuildHall: list.Add(("Btn_Fn_Guild", StringTable.T("empirebuildingdetailpresenter.fn_guild", "GUILD"), true, () => OpenFeature("Guild"))); break;
            }
            return list;
        }

        private void BuildFunctionStack(Transform panel, System.Collections.Generic.List<(string name, string label, bool enabled, Action click)> list, float bx, float by, float bw)
        {
            const float w = 440f, h = 52f, gap = 10f;
            PlateField field = PlateTextField.Load("Button_Upgrade_Clear_Normal", "label", SheetFields);
            for (int k = 0; k < list.Count; k++)
            {
                var item = list[k];
                float x = bx + (bw - w) * 0.5f, y = by - 12f - (k + 1) * h - k * gap;
                var go = new GameObject(item.name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(panel, false);
                Image image = go.GetComponent<Image>(); image.sprite = SheetSprite("Button_Upgrade_Clear_Normal"); image.preserveAspect = false; image.raycastTarget = true; SetPx(image.rectTransform, x, y, w, h);
                Button button = go.GetComponent<Button>(); button.targetGraphic = image; button.transition = Selectable.Transition.SpriteSwap; TouchTarget.Expand(image); button.interactable = item.enabled;
                button.spriteState = new SpriteState { pressedSprite = SheetSprite("Button_Upgrade_Clear_Pressed"), disabledSprite = SheetSprite("Button_Upgrade_Clear_Disabled") };
                button.onClick.AddListener(() => item.click());
                Text label = KitText(panel, item.name + "_Label", item.label, 24, KitIvory, TextAnchor.MiddleCenter, x + 50f, y - 6f, w - 100f, h + 12f);
                label.resizeTextMinSize = 18;
            }
        }

        /// <summary>P2602: closes this panel and asks the Home for the feature screen (Avatar and Train through the Empire's own Avatar callback, the rest through FeatureRoute).</summary>
        private void OpenFeature(string key)
        {
            Action<string> route = _onOpenFeature ?? FeatureRoute;
            if (route == null) { Debug.Log("[BUILDING-FN] no route for " + key); return; }
            Action close = _onClose; if (close != null) close();
            route(key);
            if (key == "Skills") { CollectionPresenter cards = UnityEngine.Object.FindFirstObjectByType<CollectionPresenter>(); if (cards != null) cards.ShowFirstCardForSkills(); }      // BLDFN: the Prison opens the Cards screen on a card, so the skill panel is the thing on screen
        }

        private void OnQuarryClaimPressed()
        {
            if (!EmpireBuildingEffectLogic.IsQuarryClaimEnabled(_kind, MyriadOfDragons.Metagame.ReleaseFlags.BuildingLaddersV2Enabled, BuildingEffects.QuarryClaimedToday(SaveManager.SaveData, System.DateTime.UtcNow))) return;
            PlayerProfile profile = SaveManager.SaveData; int added;
            QuarryClaimResult result = BuildingEffects.ClaimQuarryDaily(profile, System.DateTime.UtcNow, out added);
            if (result == QuarryClaimResult.Applied) { SaveManager.Save(); SetStatus(MyriadOfDragons.UI.StringTable.F("empirebuildingdetailpresenter.claimed_materials", "Claimed +{0} Materials.", added)); RebuildKeepingOwner(); }
            else SetStatus(result.ToString());
        }

        /// <summary>CR-67: the level line comes from the same source as the Empire map (<see cref="EmpireBuildingDisplay"/>): in a DEMO build the dummy level, otherwise the real copy.</summary>
        private string LevelLineFor(PlayerProfile profile)
        {
            return PlayerCopy(EmpireBuildingDetailCopy.FormatLevelLine(_kind, profile));     // CR-142: the profile passed in is already the truthful view
        }

        /// <summary>CR-142: ONE status line, and it is true: the running project with its time, a ready build, the real block reason ("Requires ..."), "Maximum level reached.", the later-update line, or "Ready". The shortage numbers are on the cost plates, not repeated here.</summary>
        private string StatusAndFraming(PlayerProfile profile)
        {
            string current = MyriadOfDragons.Metagame.ReleaseFlags.BuildingLaddersV2Enabled
                ? EmpireBuildingEffectLogic.CurrentEffect(_kind, profile)
                : EmpireCopyD112.CurrentEffect(_kind) ?? PlayerCopy(EmpireBuildingDetailCopy.FormatCurrentBenefit(_kind, profile));
            current = PlayerCopy(current);
            if (string.IsNullOrWhiteSpace(current)) current = StringTable.T("empirebuildingdetailpresenter.current_benefit_unavailable", "Current benefit unavailable");
            if (profile != null)
            {
                EmpireBuildingDefinition def = EmpireBuildingRoster.Get(_kind);
                EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, _kind);
                if (!def.HasUpgradeLadder)
                    return StringTable.T("empirebuildingdetailpresenter.no_upgrade_path", "No upgrade path for this building.");
                if (quote.Block == EmpireUpgradeBlock.NotYetAvailable)
                    return quote.BlockedMessage(profile.castleLevel);
                if (quote.Block == EmpireUpgradeBlock.MaxLevel)
                    return StringTable.T("empirebuildingdetailpresenter.max_level_reached", "Max level reached.");
            }
            return StatusLine(profile, _kind, EmpireConstructionTimer.UtcNowMs);
        }

        private void OnClaimPressed()
        {
            PlayerProfile profile = SaveManager.SaveData;
            EmpireConstructionState mine = EmpireConstructionSlots.ForBuilding(profile, EmpireBuildingIdMap.IdOf(_kind));     // CR-119: this building's own project (either slot)
            if (mine == null) return;
            if (!EmpireConstructionService.TryClaimComplete(profile, mine.projectId))
            {
                SetStatus(MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.nothing_to_claim", "Nothing ready to claim."));
                return;
            }
            SaveManager.Save();
            int collectedAmount = Mathf.Max(1, mine.targetLevel - EmpireBuildingLevels.LevelOf(profile, _kind));
            EmpireCollectEvents.Collected(_kind, "Level", collectedAmount);
            RaiseConstructionAnimation(_kind, "collected");
            OnStateChanged?.Invoke();
            RebuildKeepingOwner();
        }

        private EmpireBuildingPlateState _builtState;

        /// <summary>CR-553: redraws the sheet in place. BuildUI tears the old canvas down, and TeardownUI runs (and clears) the owner's <see cref="TornDown"/> callback: the Empire would then re-enable its input under a popup that is still open, and the real close would no longer restore it. The callback is held back across the rebuild.</summary>
        private void RebuildKeepingOwner()
        {
            Action owner = TornDown;
            TornDown = null;
            _noIntro = true;
            BuildUI();
            _noIntro = false;
            TornDown = owner;
        }

        /// <summary>
        /// CR-142 hook (not built yet): a construction / upgrade ANIMATION can later play on the building. Subscribers get the building and the moment ("started" when an upgrade is paid and queued, "collected" when a finished
        /// build is collected). Nothing plays today.
        /// </summary>
        public static event Action<EmpireBuildingKind, string> ConstructionAnimationRequested;
        private static void RaiseConstructionAnimation(EmpireBuildingKind kind, string moment) => ConstructionAnimationRequested?.Invoke(kind, moment);

        /// <summary>Raised after the popup itself changed the construction state (a claim), so the Empire screen can refresh its plates and rows.</summary>
        public Action OnStateChanged;

        private void Update()
        {
            if (_animClock >= 0f && _canvasObj != null) { _animClock += Time.unscaledDeltaTime; AnimateAt(_animClock); }
            // The Status line counts down while this building is under construction.
            if (_canvasObj == null || _footerText == null || Time.unscaledTime < _nextLiveRefresh) return;
            _nextLiveRefresh = Time.unscaledTime + 1f;
            PlayerProfile profile = EmpireDemoBuildings.ViewOf(SaveManager.SaveData);
            EmpireBuildingPlateState now = EmpireBuildingPlateStates.Resolve(profile, _kind);
            if (now == EmpireBuildingPlateState.Construction && profile != null && EmpireBuildingPlateStates.SecondsRemaining(profile, _kind, EmpireConstructionTimer.UtcNowMs) <= 0)
            {
                EmpireConstructionService.AdvanceIfDue(profile);      // the timer ran out while the sheet is open
                now = EmpireBuildingPlateStates.Resolve(profile, _kind);
            }
            else if (now != EmpireBuildingPlateState.Construction && profile != null && EmpireConstructionSlots.AnyBuilding(profile))
                EmpireConstructionService.AdvanceIfDue(profile);
            if (now != _builtState) { RebuildKeepingOwner(); return; }      // CR-553: CONSTRUCTION -> READY turns the UPGRADE button into COLLECT now, not on the next open
            if (now == EmpireBuildingPlateState.Construction) _footerText.text = StatusAndFraming(profile);
        }

        private EmpireBuildingDetailUpgradeResult OnUpgradePressed()
        {
            EmpireBuildingDefinition def = EmpireBuildingRoster.Get(_kind);
            var result = new EmpireBuildingDetailUpgradeResult();
            if (!def.HasUpgradeLadder)
            {
                result.Status = EmpireBuildingDetailUpgradeStatus.NonUpgradeBuilding;
                result.Message = EmpireBuildingDetailCopy.FormatVariantFraming(_kind);
                return result;
            }

            // D51: one path for every building: the existing quote decides, then EmpireConstructionRules.TryStart (through the Empire screen's
            // handler, or EmpireConstructionService directly when no handler is set). A block reason is shown here, never a dead press.
            PlayerProfile profile = SaveManager.SaveData;
            if (profile != null)
            {
                EmpireUpgradeQuote quote = EmpireUpgradeQuote.For(profile, _kind);
                if (!quote.Startable)
                {
                    result.Status = EmpireBuildingDetailUpgradeStatus.Failed;
                    result.Message = quote.Block == EmpireUpgradeBlock.MaxLevel ? StringTable.T("empirebuildingdetailpresenter.max_level_reached", "Max level reached.") : quote.BlockedMessage(profile.castleLevel);
                    SetStatus(result.Message);
                    return result;
                }

                if (_onV1Upgrade == null)
                {
                    string projectId = $"empire-{_kind.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}";
                    if (!EmpireConstructionService.TryStart(profile, EmpireBuildingIdMap.IdOf(_kind), projectId, out string error))
                    {
                        result.Status = EmpireBuildingDetailUpgradeStatus.Failed;
                        result.Message = error ?? MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.could_not_start", "Upgrade could not start.");
                        SetStatus(result.Message);
                        return result;
                    }
                    SaveManager.Save();
                }
            }

            _onV1Upgrade?.Invoke(_kind);
            result.Status = EmpireBuildingDetailUpgradeStatus.StartedV1;
            RaiseConstructionAnimation(_kind, "started");
            result.Message = MyriadOfDragons.UI.StringTable.T("empirebuildingdetailpresenter.started", "Upgrade started.");
            // The running project, its timer and CLAIM live on the Empire plate and in this panel's Status when reopened: return to the Empire.
            Close();
            return result;
        }

        private void Close()
        {
            // Exactly once: a second tap/invoke on an already-closed popup must not run the caller's close callback again.
            if (_canvasObj == null) return;
            TeardownUI();
            _onClose?.Invoke();
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
                // The OpenValues diagnostic is mapped to its short player-facing form: the
                // ActionResult Message carries the full StatusNote when values are not locked,
                // which overflows this band. Repointing only the initial CreateText would leave
                // the long string one click away from returning.
                _statusText.text = message == EmpireCastleInterlock.StatusNote
                    ? EmpireCastleInterlock.PlayerStatus
                    : (message ?? string.Empty);
        }

        private static void SetNorm(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Invoked whenever an open popup's canvas is torn down, by ANY path (X, dimmer, Upgrade, another Empire
        /// popup destroying this component, Empire leaving). The owner uses it to restore its own input, so no
        /// teardown route can leave the screen underneath with input disabled.</summary>
        public Action TornDown;

        public void TeardownUI()
        {
            _statusText = null;
            _footerText = null;
            _upgradeButtonRoot = null;
            _panelRt = _backdropRt = _artRt = null; _glow = null; _motes.Clear(); _moteImages.Clear(); _animClock = -1f;
            if (_canvasObj == null) return;
            Action tornDown = TornDown;
            TornDown = null;
            tornDown?.Invoke();
            // Deferred Destroy in Play Mode: hide first so the outgoing canvas (and its raycasts) is never
            // live beside its replacement.
            if (Application.isPlaying)
            {
                _canvasObj.SetActive(false);
                Destroy(_canvasObj);
            }
            else DestroyImmediate(_canvasObj);
            _canvasObj = null;
            if (_bakedRig != null) { if (Application.isPlaying) Destroy(_bakedRig); else DestroyImmediate(_bakedRig); _bakedRig = null; }
        }

        private void OnDestroy()
        {
            TeardownUI();
            if (_bakedRig != null) { if (Application.isPlaying) Destroy(_bakedRig); else DestroyImmediate(_bakedRig); _bakedRig = null; }      // P2535: TeardownUI returns early when the canvas is already gone; the render rig must still go (a leaked rig drew the previous building, e.g. the Castle's spires over the Training Grounds)
        }
    }
}
