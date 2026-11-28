using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// The CARDS tab drawn from the Cards3DV1 kit as the approved UX60 CARDS layout (three columns, one backdrop, one shell). This file owns the visual layer of the two left columns
    /// and the logic that fills it: it reads the selected card and the evolution preview through the existing rules (CollectionEvolutionPreview, AttemptEvolve, AttemptBurn) and decides nothing itself.
    ///
    /// LEFT column (x 48-520): the big card. The art window (clipped) holds the shared 3D viewer (<see cref="FigureViewer3D"/>: sharp, lit, idle-animated) or, when the card has no baked model,
    /// its 2D standee; the rarity frame is drawn OVER the window so the figure can never spill onto its ornament. The level ring and class medallion sit on its corners, the stars, ATK and HP rows and the Permit pill
    /// stand under it.
    /// MIDDLE column (x 548-1219): the card name on its banner, the art banner, two skill rows, then the Evolve block: ATK / HP before and after, the step track, the requirement rows (COPIES / GOLD / CREDIT,
    /// and PERMIT when the step needs one) and the EVOLVE and BURN buttons. BURN opens a small menu with the four burn paths.
    /// RIGHT column (x 1244-1872): the owned-cards grid with its chips (see CollectionPresenter.cs).
    ///
    /// Every child of a column is placed in PIXELS inside its column (top-left anchors, pivot (0,1)); the boxes below are the layout and are asserted by Cards3DCollectionLayoutTests.
    /// No legacy layer is kept: the old hidden big-card host, stat texts, controls row, class-chip strip, detail popup and evolution info text were deleted, not hidden.
    /// </summary>
    public partial class CollectionPresenter
    {
        private const string C3dRoot = "UI/Cards3DV1/pieces/";
        private const string ChromeFields = "UI/plate_text_fields_chrome3dv1";

        // ---- the three columns, canvas boxes (left, top, width, height) in 1920x1080 px; read by the layout test
        /// <summary>The CARDS slot of the TabTrio strip (the first of its three measured slots).</summary>
        public static readonly Vector4 C3dTabCardsBox = new Vector4(297f, 48f, 155f, 48f);
        public static readonly Vector4 C3dDetailFrameBox = new Vector4(48f, 140f, 472f, 908f);      // left: the big card
        public static readonly Vector4 C3dEvolutionBox = new Vector4(548f, 140f, 671f, 908f);       // middle: name, art banner, skills, Evolve
        public static readonly Vector4 C3dGridPanelBox = new Vector4(1244f, 140f, 628f, 908f);      // right: the owned-cards grid
        public static readonly Vector4 C3dChipFilterBox = new Vector4(1256f, 146f, 185f, 66f);
        public static readonly Vector4 C3dChipSearchBox = new Vector4(1453f, 146f, 206f, 65f);
        public static readonly Vector4 C3dChipSortBox = new Vector4(1671f, 146f, 172f, 66f);
        /// <summary>The four state chips (All / In deck / Can evolve / New) in one row under the chips, widths and the gap between them.</summary>
        public static readonly float[] C3dStateChipWidths = { 112f, 138f, 196f, 112f };
        public const float C3dStateChipGap = 8f;

        // ---- left column, boxes (x, y, w, h) in px from the column's top-left
        public static readonly Vector4 C3dFrameLocal = new Vector4(69f, 6f, 333f, 580f);
        public static readonly Vector4 C3dLevelRingLocal = new Vector4(24f, 2f, 88f, 88f);
        public static readonly Vector4 C3dClassMedallionLocal = new Vector4(348f, 10f, 70f, 77f);
        public static readonly Vector4 C3dStarsLocal = new Vector4(131f, 590f, 210f, 51f);
        public static readonly Vector4 C3dAtkRowLocal = new Vector4(111f, 657f, 250f, 65f);      // CR-621: Skill_Row is 731 x 190 (3.85:1): 250 x 65      // CR-605: was 330 wide; sized to "ATK 4" and centred
        public static readonly Vector4 C3dHpRowLocal = new Vector4(111f, 747f, 250f, 65f);
        public static readonly Vector4 C3dPermitLocal = new Vector4(110f, 833f, 252f, 63f);

        // ---- middle column, boxes (x, y, w, h) in px from the column's top-left
        public static readonly Vector4 C3dNameBandLocal = new Vector4(290f, 61f, 357f, 69f);      // CR-621: Name_Band is 520 x 101 (5.15:1)
        public static readonly Vector4 C3dArtBannerLocal = new Vector4(24f, 12f, 252f, 168f);      // a 3:2 well for the card art (the name banner stands beside it)
        public static readonly Vector4 C3dSkillRow1Local = new Vector4(116f, 187f, 385f, 100f);
        public static readonly Vector4 C3dSkillRow2Local = new Vector4(116f, 293f, 385f, 100f);
        public static readonly Vector4 C3dEvoHeaderLocal = new Vector4(24f, 401f, 200f, 40f);
        public static readonly Vector4 C3dEvoTrackLocal = new Vector4(232f, 405f, 300f, 32f);
        public static readonly Vector4 C3dEvoStepLabelLocal = new Vector4(540f, 401f, 107f, 40f);
        public static readonly Vector4 C3dDeltaCurLocal = new Vector4(62f, 447f, 243f, 56f);
        public static readonly Vector4 C3dDeltaArrowLocal = new Vector4(313f, 457f, 44f, 36f);
        public static readonly Vector4 C3dDeltaNextLocal = new Vector4(365f, 447f, 243f, 56f);
        public const float C3dReqX = 162f, C3dReqY = 511f, C3dReqW = 347f, C3dReqH = 42f, C3dReqPitch = 46f;      // R4 Cards overlap: the requirement bands start BELOW the ATK / HP delta rows (they used to start at y 460 inside them)      // four compact, separate requirement bands leave room for the skill controls below
        public const int C3dReqRows = 4;
        public static readonly Vector4 C3dEvolveButtonLocal = new Vector4(105f, 696f, 224f, 46f);      // R4 Cards: Req rows end at 667, buttons 672..720, status 722..748, skill panel 752..892 (inside the 908 frame)
        public static readonly Vector4 C3dBurnButtonLocal = new Vector4(341f, 696f, 224f, 46f);
        public static readonly Vector4 C3dStatusLocal = new Vector4(24f, 752f, 623f, 24f);
        /// <summary>The BURN menu panel, canvas px: it opens above the BURN button.</summary>
        public static readonly Vector4 C3dBurnMenuBox = new Vector4(875f, 661f, 252f, 264f);

        private Image _c3dFrameImg, _c3dClassImg, _c3dStarsImg, _c3dArt, _c3dBannerArt, _c3dSkillIcon1, _c3dSkillIcon2, _c3dEvoArrow;
        private RectTransform _c3dWindowRect, _c3dArtRect, _c3dFigureRect, _c3dBannerArtRect, _c3dAtkRow, _c3dHpRow;
        private FigureViewer3D _c3dViewer;
        private Text _c3dLevel, _c3dTitle, _c3dDesc, _c3dAtk, _c3dHp, _c3dSkillText1, _c3dSkillText2, _c3dDeltaCur, _c3dDeltaNext, _c3dStepLabel, _c3dEvolveLabel, _c3dFilter, _c3dSort, _c3dStarCount;
        private readonly Text[] _c3dNeed = new Text[C3dReqRows], _c3dNeedPill = new Text[C3dReqRows], _c3dHavePill = new Text[C3dReqRows];
        private readonly Image[] _c3dReqIcon = new Image[C3dReqRows], _c3dTrackGems = new Image[4];
        private readonly GameObject[] _c3dReqRow = new GameObject[C3dReqRows];
        private Button _c3dEvolveButton, _c3dBurnButton;
        private Image _c3dEvolveImage;
        private GameObject _burnMenu;
        private GameObject _duplicateSelector;
        private Button _duplicateConfirm, _duplicateChoice;
        private int _selectedSacrificeCount;
        private Button _duplicateSlot2; private Text _duplicateSlot1State, _duplicateSlot2State, _duplicateTargetName; private Image _duplicateTargetArt;

        // ------------------------------------------------------------------------------------------------ small builders (pixel placement inside the parent)

        private static Sprite C3dSprite(string piece)
        {
            Sprite sp = Resources.Load<Sprite>(C3dRoot + piece);
            if (sp == null) Debug.LogWarning("[Cards3DV1] Missing sprite '" + piece + "'.");
            return sp;
        }

        private static RectTransform NewColumn(Transform parent, string name, Vector4 canvasBox)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            DeckShellKit.Place((RectTransform)go.transform, canvasBox);      // the parent is the canvas, so the fractions of 1920x1080 are exact here
            return (RectTransform)go.transform;
        }

        /// <summary>A kit piece at a box in px from the parent's top-left.</summary>
        private Image C3dPlate(Transform parent, string name, string piece, Vector4 localBox, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            PlaceLocal((RectTransform)go.transform, localBox.x, localBox.y, localBox.z, localBox.w);
            Image img = go.GetComponent<Image>();
            img.sprite = C3dSprite(piece);
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = raycast;
            img.enabled = img.sprite != null;
            return img;
        }

        /// <summary>An image in one measured field of a plate (fractions of the plate, which is its parent).</summary>
        private static Image C3dFieldImage(Transform plate, string plateName, string field, string name, string fieldsResource = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(plate, false);
            PlateField f = PlateTextField.Load(plateName, field, fieldsResource ?? DeckShellKit.Cards3DFields);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(f.x0, 1f - f.y1); rt.anchorMax = new Vector2(f.x1, 1f - f.y0); rt.offsetMin = rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.preserveAspect = true; img.raycastTarget = false; img.enabled = false;
            return img;
        }

        /// <summary>Cinzel text in a box in px from the parent's top-left; best-fit between 18 px and <paramref name="size"/>, wraps inside its box.</summary>
        private static Text C3dText(Transform parent, string name, string text, int size, Color color, bool bold, TextAnchor anchor, Vector4 localBox)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            PlaceLocal((RectTransform)go.transform, localBox.x, localBox.y, localBox.z, localBox.w);
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : (HomeArtBoundLayout.CinzelRegular() ?? HomeArtBoundLayout.CinzelBold());
            t.text = text ?? string.Empty;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>The largest uniform fit of a sprite inside a box, centred (px from the column's top-left).</summary>
        private static Rect FitInside(Vector4 box, Sprite sp)
        {
            if (sp == null || sp.rect.height <= 0f) return new Rect(box.x, box.y, box.z, box.w);
            float aspect = sp.rect.width / sp.rect.height, w = box.z, h = w / aspect;
            if (h > box.w) { h = box.w; w = h * aspect; }
            return new Rect(box.x + (box.z - w) * 0.5f, box.y + (box.w - h) * 0.5f, w, h);
        }

        // ------------------------------------------------------------------------------------------------ the left and middle columns

        private void BuildCardColumns()
        {
            Transform cv = _canvasObj.transform;

            // ======================================================== LEFT: the big card
            RectTransform left = NewColumn(cv, "CardDetailColumn", C3dDetailFrameBox);

            var windowGo = new GameObject("ArtWindow", typeof(RectTransform), typeof(RectMask2D));      // the art and the 3D figure are clipped to the frame's inner window
            windowGo.transform.SetParent(left, false);
            _c3dWindowRect = (RectTransform)windowGo.transform;
            var backGo = new GameObject("ArtBack", typeof(RectTransform), typeof(Image));
            backGo.transform.SetParent(windowGo.transform, false);
            UISharedFoundation.StretchFull((RectTransform)backGo.transform);
            Image backImg = backGo.GetComponent<Image>(); backImg.color = new Color(0.03f, 0.05f, 0.09f, 1f); backImg.raycastTarget = false;
            var artGo = new GameObject("Art", typeof(RectTransform), typeof(Image));
            artGo.transform.SetParent(windowGo.transform, false);
            _c3dArtRect = (RectTransform)artGo.transform;
            UISharedFoundation.StretchFull(_c3dArtRect);
            _c3dArt = artGo.GetComponent<Image>();
            _c3dArt.preserveAspect = true; _c3dArt.raycastTarget = false; _c3dArt.enabled = false;
            var figureGo = new GameObject("FigureRender", typeof(RectTransform), typeof(RawImage), typeof(FigureViewer3D));
            figureGo.transform.SetParent(windowGo.transform, false);
            _c3dFigureRect = (RectTransform)figureGo.transform;
            _c3dFigureRect.anchorMin = _c3dFigureRect.anchorMax = new Vector2(0.5f, 0.5f); _c3dFigureRect.pivot = new Vector2(0.5f, 0.5f); _c3dFigureRect.anchoredPosition = Vector2.zero;
            RawImage figureTarget = figureGo.GetComponent<RawImage>();
            figureTarget.raycastTarget = false; figureTarget.enabled = false;
            _c3dViewer = figureGo.GetComponent<FigureViewer3D>();
            _c3dViewer.Target = figureTarget;
            _c3dViewer.Fallback2D = _c3dArt;

            var frameGo = new GameObject("CardDetailFrame", typeof(RectTransform), typeof(Image));      // over the window: the ornament covers whatever the figure's edge does
            frameGo.transform.SetParent(left, false);
            _c3dFrameImg = frameGo.GetComponent<Image>();
            _c3dFrameImg.type = Image.Type.Simple; _c3dFrameImg.preserveAspect = false; _c3dFrameImg.raycastTarget = false;
            ApplyFrame(4);

            Image ring = C3dPlate(left, "LevelRing", "Badge_Level_Ring", C3dLevelRingLocal);
            _c3dLevel = DeckShellKit.AddFieldText(ring.transform, "Badge_Level_Ring", "icon_window", "1", 24, DeckShellKit.Ivory, true);
            _c3dClassImg = C3dPlate(left, "ClassMedallion", "Class_Warrior", C3dClassMedallionLocal);
            C3dPlate(left, "StarsEmpty", "Stars_Empty_Row", C3dStarsLocal);
            _c3dStarsImg = C3dPlate(left, "Stars", "Stars_Filled_Row", C3dStarsLocal);
            _c3dStarsImg.type = Image.Type.Filled; _c3dStarsImg.fillMethod = Image.FillMethod.Horizontal; _c3dStarsImg.fillOrigin = 0;
            _c3dStarCount = DeckShellKit.AddFieldText(_c3dStarsImg.transform, "Stars_Filled_Row", "label", "", 20, DeckShellKit.Gold, true, TextAnchor.MiddleCenter);
            _c3dStarCount.gameObject.name = "RarityStarCount";
            _c3dStarCount.resizeTextForBestFit = true; _c3dStarCount.resizeTextMinSize = 18; _c3dStarCount.resizeTextMaxSize = 24;
            Image atkRow = C3dPlate(left, "StatRow", "Skill_Row", C3dAtkRowLocal);      // (the kit names: Skill_Row is the plain row with the compass medallion)
            _c3dAtkRow = atkRow.rectTransform;
            _c3dAtk = DeckShellKit.AddFieldText(atkRow.transform, "Skill_Row", "label", string.Empty, 26, DeckShellKit.Ivory, true, TextAnchor.MiddleCenter);
            Image hpRow = C3dPlate(left, "StatRow2", "Skill_Row", C3dHpRowLocal);
            _c3dHpRow = hpRow.rectTransform;
            _c3dHp = DeckShellKit.AddFieldText(hpRow.transform, "Skill_Row", "label", string.Empty, 26, DeckShellKit.Ivory, true, TextAnchor.MiddleCenter);
            BuildPermitPill(left);

            // ======================================================== MIDDLE: name, art banner, skills, Evolve
            RectTransform mid = NewColumn(cv, "CardInfoColumn", C3dEvolutionBox);
            Image midPanel = mid.gameObject.AddComponent<Image>();
            DeckShellKit.SkinPanel(midPanel, "C_GridPanel_FrameRing");      // the one panel frame of the tab (the grid panel wears the same)
            midPanel.raycastTarget = false;

            Image band = C3dPlate(mid, "NameBand", "Name_Band", C3dNameBandLocal);
            _c3dTitle = DeckShellKit.AddFieldText(band.transform, "Name_Band", "text_window", string.Empty, 28, DeckShellKit.Gold, true, TextAnchor.MiddleCenter);
            _c3dTitle.gameObject.name = "T_title_desc";
            _c3dDesc = DeckShellKit.AddFieldText(band.transform, "Name_Band", "text_window", string.Empty, 20, DeckShellKit.Ivory, false, TextAnchor.MiddleCenter);
            _c3dDesc.gameObject.name = "T_desc";
            RectTransform tr = _c3dTitle.rectTransform, dr = _c3dDesc.rectTransform;
            float cut = Mathf.Lerp(tr.anchorMin.y, tr.anchorMax.y, 0.4f);      // the name takes the upper 60 percent of the banner's text window, the archetype line the lower 40
            tr.anchorMin = new Vector2(tr.anchorMin.x, cut); dr.anchorMax = new Vector2(dr.anchorMax.x, cut);
            // CR-651: the banner is only 69 px tall; the upper 60 percent of its text window was under the 18 px best-fit minimum, so Truncate drew NOTHING (an empty bar). The name now takes the whole band (at least 24 px, fitted to one line) and the archetype line is dropped (the skill row says it)
            tr.anchorMin = new Vector2(0.10f, 0.10f); tr.anchorMax = new Vector2(0.90f, 0.90f);      // CR-840: clear of the plate end ornaments tr.offsetMin = tr.offsetMax = Vector2.zero;
            _c3dTitle.resizeTextMinSize = 18; _c3dTitle.resizeTextMaxSize = 24;      // R4: one line (30 px wrapped SPARTAN WARRIOR onto two) _c3dTitle.horizontalOverflow = HorizontalWrapMode.Wrap; _c3dTitle.verticalOverflow = VerticalWrapMode.Overflow;
            _c3dDesc.enabled = false;

            var bannerGo = new GameObject("ArtBanner", typeof(RectTransform), typeof(RectMask2D));
            bannerGo.transform.SetParent(mid, false);
            PlaceLocal((RectTransform)bannerGo.transform, C3dArtBannerLocal.x, C3dArtBannerLocal.y, C3dArtBannerLocal.z, C3dArtBannerLocal.w);
            var bannerBack = new GameObject("BannerBack", typeof(RectTransform), typeof(Image));
            bannerBack.transform.SetParent(bannerGo.transform, false);
            UISharedFoundation.StretchFull((RectTransform)bannerBack.transform);
            Image bannerBackImg = bannerBack.GetComponent<Image>(); bannerBackImg.color = new Color(0.03f, 0.05f, 0.09f, 1f); bannerBackImg.raycastTarget = false;
            var bannerArtGo = new GameObject("BannerArt", typeof(RectTransform), typeof(Image));
            bannerArtGo.transform.SetParent(bannerGo.transform, false);
            _c3dBannerArtRect = (RectTransform)bannerArtGo.transform;
            _c3dBannerArtRect.anchorMin = _c3dBannerArtRect.anchorMax = new Vector2(0f, 1f); _c3dBannerArtRect.pivot = new Vector2(0f, 1f);
            _c3dBannerArt = bannerArtGo.GetComponent<Image>(); _c3dBannerArt.raycastTarget = false; _c3dBannerArt.enabled = false;
            var bannerRingGo = new GameObject("ArtBannerRing", typeof(RectTransform), typeof(Image));
            bannerRingGo.transform.SetParent(mid, false);
            PlaceLocal((RectTransform)bannerRingGo.transform, C3dArtBannerLocal.x, C3dArtBannerLocal.y, C3dArtBannerLocal.z, C3dArtBannerLocal.w);
            Image bannerRing = bannerRingGo.GetComponent<Image>();
            // CR-636 item 4b: no ring over the landscape art banner (CR-634 put a portrait Frame_Rarity, about 103 x 168, across a 252 x 168 banner; the big card on the left already wears the rarity frame). The object stays, empty and disabled, so the layout and the names are unchanged.
            bannerRing.sprite = null; bannerRing.raycastTarget = false; bannerRing.enabled = false;

            Image skill1 = C3dPlate(mid, "SkillRow1", "Skill_Row", C3dSkillRow1Local);
            _c3dSkillIcon1 = C3dFieldImage(skill1.transform, "Skill_Row", "icon_window", "SkillIcon");
            _c3dSkillText1 = DeckShellKit.AddFieldText(skill1.transform, "Skill_Row", "label", string.Empty, 20, DeckShellKit.Ivory, false, TextAnchor.MiddleLeft);
            _c3dSkillText1.verticalOverflow = VerticalWrapMode.Truncate; InsetSkillLabel(_c3dSkillText1);
            Image skill2 = C3dPlate(mid, "SkillRow2", "Skill_Row", C3dSkillRow2Local);
            _c3dSkillIcon2 = C3dFieldImage(skill2.transform, "Skill_Row", "icon_window", "SkillIcon");
            _c3dSkillText2 = DeckShellKit.AddFieldText(skill2.transform, "Skill_Row", "label", string.Empty, 20, DeckShellKit.Ivory, false, TextAnchor.MiddleLeft);
            _c3dSkillText2.verticalOverflow = VerticalWrapMode.Truncate; InsetSkillLabel(_c3dSkillText2);

            // ---- the Evolve block
            Image evoHeader = C3dPlate(mid, "EvolutionHeader", "Header_Title_Evolution", C3dEvoHeaderLocal);
            Text evoHeaderText = DeckShellKit.AddFieldText(evoHeader.transform, "Header_Title_Evolution", "label", StringTable.T("collectionpresenter_cards3d.evolution", "EVOLUTION"), 22, DeckShellKit.Gold, true, TextAnchor.MiddleCenter);
            evoHeaderText.verticalOverflow = VerticalWrapMode.Overflow;      // CR-928: the plate's label field is about 18 px tall: one line overflows instead of vanishing
            Image track = C3dPlate(mid, "StepTrack", "Track_Progress_4Nodes", C3dEvoTrackLocal);
            Sprite gem = C3dSprite("Gem_Element2_Gold");
            for (int i = 0; i < _c3dTrackGems.Length; i++)
            {
                _c3dTrackGems[i] = C3dFieldImage(track.transform, "Track_Progress_4Nodes", "node_" + (i + 1), "TrackGem_" + i);
                _c3dTrackGems[i].sprite = gem;
            }
            _c3dStepLabel = C3dText(mid, "StepLabel", string.Empty, 20, DeckShellKit.Ivory, true, TextAnchor.MiddleRight, C3dEvoStepLabelLocal);

            Image dc = C3dPlate(mid, "DeltaCurrent", "Row_Delta_Current", C3dDeltaCurLocal);
            _c3dDeltaCur = DeckShellKit.AddFieldText(dc.transform, "Row_Delta_Current", "label", string.Empty, 22, DeckShellKit.Ivory, true, TextAnchor.MiddleCenter);
            _c3dDeltaCur.resizeTextForBestFit = true; _c3dDeltaCur.resizeTextMinSize = 18; _c3dDeltaCur.resizeTextMaxSize = 22; _c3dDeltaCur.horizontalOverflow = HorizontalWrapMode.Wrap; _c3dDeltaCur.verticalOverflow = VerticalWrapMode.Truncate;
            _c3dEvoArrow = C3dPlate(mid, "EvoArrow", "Arrow_Delta_Green", C3dDeltaArrowLocal);
            Image dn = C3dPlate(mid, "DeltaNext", "Row_Delta_Next", C3dDeltaNextLocal);
            _c3dDeltaNext = DeckShellKit.AddFieldText(dn.transform, "Row_Delta_Next", "label", string.Empty, 22, DeckShellKit.Ivory, true, TextAnchor.MiddleCenter);
            _c3dDeltaNext.resizeTextForBestFit = true; _c3dDeltaNext.resizeTextMinSize = 18; _c3dDeltaNext.resizeTextMaxSize = 22; _c3dDeltaNext.horizontalOverflow = HorizontalWrapMode.Wrap; _c3dDeltaNext.verticalOverflow = VerticalWrapMode.Truncate;

            for (int i = 0; i < C3dReqRows; i++)
            {
                Image row = C3dPlate(mid, "ReqPanel_" + i, "Panel_Requirements", new Vector4(C3dReqX, C3dReqY + i * C3dReqPitch, C3dReqW, C3dReqH));
                _c3dReqRow[i] = row.gameObject;
                var ic = new GameObject("ReqIcon", typeof(RectTransform), typeof(Image)); ic.transform.SetParent(row.transform, false);
                { var irt = (RectTransform)ic.transform; irt.anchorMin = new Vector2(0.036f, 0.2f); irt.anchorMax = new Vector2(0.14f, 0.8f); irt.offsetMin = irt.offsetMax = Vector2.zero; }      // inside the round socket at the left of the piece
                _c3dReqIcon[i] = ic.GetComponent<Image>(); _c3dReqIcon[i].preserveAspect = true; _c3dReqIcon[i].raycastTarget = false;
                _c3dNeed[i] = DeckShellKit.AddFieldText(row.transform, "none", "none", string.Empty, 20, DeckShellKit.Ivory, true, TextAnchor.MiddleCenter, DeckShellKit.Cards3DFields);
                _c3dNeed[i].gameObject.name = "T_need_have_" + (i + 1);
                RectTransform nr = _c3dNeed[i].rectTransform; nr.anchorMin = new Vector2(0.19f, 0.04f); nr.anchorMax = new Vector2(0.45f, 0.96f); nr.offsetMin = nr.offsetMax = Vector2.zero;
                _c3dNeed[i].resizeTextForBestFit = true; _c3dNeed[i].resizeTextMinSize = 18; _c3dNeed[i].resizeTextMaxSize = 22; _c3dNeed[i].horizontalOverflow = HorizontalWrapMode.Wrap; _c3dNeed[i].verticalOverflow = VerticalWrapMode.Truncate;
                _c3dNeedPill[i] = DeckShellKit.AddFieldText(row.transform, "Panel_Requirements", "need_pill", string.Empty, 18, Color.white, true);
                _c3dHavePill[i] = DeckShellKit.AddFieldText(row.transform, "Panel_Requirements", "have_pill", string.Empty, 18, Color.white, true);
                foreach (Text pill in new[] { _c3dNeedPill[i], _c3dHavePill[i] })
                {
                    // the pill field is shorter than a text line: the count overflows its pill, centred, never truncated
                    pill.resizeTextForBestFit = true; pill.resizeTextMinSize = 18; pill.resizeTextMaxSize = 22; pill.fontSize = 22; pill.horizontalOverflow = HorizontalWrapMode.Wrap; pill.verticalOverflow = VerticalWrapMode.Truncate; pill.alignment = TextAnchor.MiddleCenter;
                    // Owner QA 2026-11-08: "100.2K/3K" overflowed the 74 px pill. The count now spans both pill fields (about 163 px of the plate), still on the plate's own line.
                    RectTransform pr = pill.rectTransform; pr.anchorMin = new Vector2(0.60f, 0.04f); pr.anchorMax = new Vector2(0.94f, 0.96f); pr.offsetMin = pr.offsetMax = Vector2.zero; pill.alignment = TextAnchor.MiddleRight;      // CR-607: inside the bar's own right half, right-aligned      // CR-605: an explicit line (the measured field was shorter than a text line, so the count never showed)
                }
            }

            // EVOLVE: one button over the gold plate piece; the silver plate when the existing preview says the evolution cannot happen
            var btnGo = new GameObject("Btn_Evolve", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(mid, false);
            PlaceLocal((RectTransform)btnGo.transform, C3dEvolveButtonLocal.x, C3dEvolveButtonLocal.y, C3dEvolveButtonLocal.z, C3dEvolveButtonLocal.w);
            _c3dEvolveImage = btnGo.GetComponent<Image>();
            _c3dEvolveImage.sprite = C3dSprite("Evolution_Button_Gold"); _c3dEvolveImage.preserveAspect = false; _c3dEvolveImage.raycastTarget = true;
            _c3dEvolveButton = btnGo.GetComponent<Button>();
            _c3dEvolveButton.targetGraphic = _c3dEvolveImage; _c3dEvolveButton.transition = Selectable.Transition.None;
            _c3dEvolveButton.onClick.AddListener(BeginSacrificeSelection);
            _c3dEvolveLabel = DeckShellKit.AddFieldText(btnGo.transform, "Evolution_Button_Gold", "label", StringTable.T("collectionpresenter_cards3d.evolve", "EVOLVE"), 26, new Color(0.18f, 0.1f, 0.03f, 1f), true);

            // BURN: opens the burn menu (offered only with a surplus copy, see RebuildDetailActions)
            var burnGo = new GameObject("Btn_Burn", typeof(RectTransform), typeof(Image), typeof(Button));
            burnGo.transform.SetParent(mid, false);
            PlaceLocal((RectTransform)burnGo.transform, C3dBurnButtonLocal.x, C3dBurnButtonLocal.y, C3dBurnButtonLocal.z, C3dBurnButtonLocal.w);
            Image burnImg = burnGo.GetComponent<Image>();
            burnImg.sprite = C3dSprite("Evolution_Button_Silver"); burnImg.preserveAspect = false; burnImg.raycastTarget = true;
            _c3dBurnButton = burnGo.GetComponent<Button>();
            _c3dBurnButton.targetGraphic = burnImg; _c3dBurnButton.transition = Selectable.Transition.None;
            _c3dBurnButton.onClick.AddListener(ToggleBurnMenu);
            DeckShellKit.AddFieldText(burnGo.transform, "Evolution_Button_Silver", "label", StringTable.T("collectionpresenter_cards3d.burn", "BURN"), 26, new Color(0.93f, 0.92f, 0.9f, 1f), true);
            burnGo.SetActive(false);

            _detailStatusText = C3dText(mid, "DetailStatus", string.Empty, 20, new Color(0.95f, 0.82f, 0.55f), false, TextAnchor.UpperCenter, C3dStatusLocal);
            BuildCardSkillPanel(mid);
            BuildDuplicateSelector(cv);
        }

        private void BuildDuplicateSelector(Transform canvasRoot)
        {
            _duplicateSelector = new GameObject("DuplicateSelector", typeof(RectTransform), typeof(Image));
            _duplicateSelector.transform.SetParent(canvasRoot, false);
            // R4 Cards: the selector is a MODAL: a full-screen dim scrim (nothing behind is clickable or readable through it) and ONE centred panel (650..1270 x 240..840),
            // instead of a 620x620 box dropped over the owned-cards grid and the Evolve block. Children use canvas px (the scrim is the full 1920x1080 canvas).
            DeckShellKit.Place((RectTransform)_duplicateSelector.transform, new Vector4(0f, 0f, 1920f, 1080f));
            Image scrim = _duplicateSelector.GetComponent<Image>(); scrim.color = new Color(0.02f, 0.02f, 0.04f, 1f); scrim.raycastTarget = true;
            var backGo = new GameObject("DuplicateSelectorBacking", typeof(RectTransform), typeof(Image)); backGo.transform.SetParent(_duplicateSelector.transform, false);      // P2680: the frame art is see-through inside; an opaque plate keeps the list from showing in the card
            DeckShellKit.Place((RectTransform)backGo.transform, new Vector4(606f, 196f, 708f, 688f)); Image back = backGo.GetComponent<Image>(); back.color = new Color(0.06f, 0.06f, 0.09f, 1f); back.raycastTarget = false;
            var panelGo = new GameObject("DuplicateSelectorPanel", typeof(RectTransform), typeof(Image)); panelGo.transform.SetParent(_duplicateSelector.transform, false);
            DeckShellKit.Place((RectTransform)panelGo.transform, new Vector4(600f, 190f, 720f, 700f));
            Image panel = panelGo.GetComponent<Image>(); panel.sprite = Resources.Load<Sprite>("UI/DeckBuilderKit/C_GridPanel_FrameRing"); panel.color = Color.white; panel.type = Image.Type.Simple; panel.raycastTarget = true;
            // P2583: header, a gold TARGET card, two red SACRIFICE slots, the copies line, CONFIRM and CANCEL all inside the 720 x 700 modal card
            Text heading = AddUpgradeText(_duplicateSelector.transform, "DuplicateSelectorTitle", StringTable.T("collectionpresenter_cards3d.choose_sacrifice", "CHOOSE CARDS TO SACRIFICE"), 30, new Vector4(630f, 212f, 660f, 56f), TextAnchor.MiddleCenter);
            heading.color = DeckShellKit.Gold;
            Text copyLine = AddUpgradeText(_duplicateSelector.transform, "DuplicateSelectorCopies", string.Empty, 24, new Vector4(630f, 274f, 660f, 40f), TextAnchor.MiddleCenter);
            Color gold = new Color(0.86f, 0.68f, 0.26f, 1f), red = new Color(0.55f, 0.10f, 0.10f, 1f);
            AddUpgradeText(_duplicateSelector.transform, "DuplicateTargetLabel", StringTable.T("collectionpresenter_cards3d.target", "TARGET"), 24, new Vector4(640f, 330f, 230f, 32f), TextAnchor.MiddleCenter).color = gold;
            C3dPlate(_duplicateSelector.transform, "DuplicateTargetFrame", "Frame_Rarity7_Radiant", new Vector4(640f, 366f, 230f, 310f));
            var targetArtGo = new GameObject("DuplicateTargetArt", typeof(RectTransform), typeof(Image)); targetArtGo.transform.SetParent(_duplicateSelector.transform, false);
            PlaceLocal((RectTransform)targetArtGo.transform, 652f, 378f, 206f, 250f);
            Image tArt = targetArtGo.GetComponent<Image>(); tArt.preserveAspect = true; tArt.enabled = false; tArt.raycastTarget = false; _duplicateTargetArt = tArt;
            _duplicateTargetName = AddUpgradeText(_duplicateSelector.transform, "DuplicateTargetName", string.Empty, 20, new Vector4(646f, 632f, 218f, 36f), TextAnchor.MiddleCenter);
            _duplicateChoice = AddSacrificeSlot("DuplicateChoice", StringTable.T("collectionpresenter_cards3d.sacrifice_1", "SACRIFICE 1"), new Vector4(910f, 366f, 370f, 146f), red, () => SelectSacrificeSlot(1), out _duplicateSlot1State);
            _duplicateSlot2 = AddSacrificeSlot("DuplicateChoice2", StringTable.T("collectionpresenter_cards3d.sacrifice_2", "SACRIFICE 2"), new Vector4(910f, 530f, 370f, 146f), red, () => SelectSacrificeSlot(2), out _duplicateSlot2State);
            AddUpgradeButton(_duplicateSelector.transform, "DuplicateAutoSelect", StringTable.T("collectionpresenter_cards3d.auto_select_fodder", "AUTO-SELECT FODDER"), new Vector4(910f, 690f, 370f, 58f), AutoSelectSacrifice);
            AddUpgradeText(_duplicateSelector.transform, "DuplicatePreview", StringTable.T("collectionpresenter_cards3d.result_preview", "RESULT PREVIEW"), 20, new Vector4(640f, 676f, 230f, 32f), TextAnchor.MiddleCenter).color = gold;
            _duplicateConfirm = AddUpgradeButton(_duplicateSelector.transform, "DuplicateConfirm", StringTable.T("collectionpresenter_cards3d.confirm", "CONFIRM"), new Vector4(700f, 752f, 520f, 64f), ConfirmSacrifice);
            AddUpgradeButton(_duplicateSelector.transform, "DuplicateCancel", StringTable.T("collectionpresenter_cards3d.cancel", "CANCEL"), new Vector4(700f, 826f, 520f, 48f), () => { if (_duplicateSelector != null) _duplicateSelector.SetActive(false); });
            _duplicateSelector.SetActive(false);
            _duplicateConfirm.gameObject.SetActive(false);
        }

        private static Text AddUpgradeText(Transform parent, string name, string value, int size, Vector4 box, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            DeckShellKit.Place((RectTransform)go.transform, box); Text t = go.GetComponent<Text>(); t.text = value; t.font = HomeArtBoundLayout.CinzelBold(); t.fontSize = size; t.color = DeckShellKit.Ivory; t.alignment = anchor; t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false; return t;
        }

        private Button AddUpgradeButton(Transform parent, string name, string value, Vector4 box, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false); DeckShellKit.Place((RectTransform)go.transform, box); Image image = go.GetComponent<Image>(); image.sprite = C3dSprite("Evolution_Button_Silver"); image.type = Image.Type.Simple; image.color = Color.white; Button button = go.GetComponent<Button>(); button.targetGraphic = image; button.onClick.AddListener(action); Text label = AddUpgradeText(go.transform, "Label", value, 26, Vector4.zero, TextAnchor.MiddleCenter); StretchIn(label.rectTransform, 0.03f, 0.1f, 0.97f, 0.9f); label.color = Color.white; return button;
        }

        private void BeginSacrificeSelection()
        {
            if (_selectedCard == null || _duplicateSelector == null) return;
            _selectedSacrificeCount = 0; _duplicateSelector.SetActive(true); _duplicateSelector.transform.SetAsLastSibling(); if (_duplicateConfirm != null) _duplicateConfirm.gameObject.SetActive(true); RefreshDuplicateSelector();
        }

        private static void StretchIn(RectTransform rt, float x0, float y0, float x1, float y1) { rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1); rt.offsetMin = rt.offsetMax = Vector2.zero; }

        private Button AddSacrificeSlot(string name, string label, Vector4 box, Color fill, UnityEngine.Events.UnityAction action, out Text state)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(_duplicateSelector.transform, false);
            DeckShellKit.Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>(); img.sprite = C3dSprite("Evolution_Button_Silver"); img.type = Image.Type.Simple; img.color = Color.white; Button b = go.GetComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(action);
            Text lbl = AddUpgradeText(go.transform, "Label", label, 28, Vector4.zero, TextAnchor.MiddleCenter); StretchIn(lbl.rectTransform, 0.08f, 0.5f, 0.92f, 0.95f);
            state = AddUpgradeText(go.transform, "State", string.Empty, 22, Vector4.zero, TextAnchor.MiddleCenter); StretchIn(state.rectTransform, 0.05f, 0.08f, 0.95f, 0.5f);
            state.color = new Color(1f, 0.92f, 0.8f);
            return b;
        }

        /// <summary>P2680: fodder copies the evolve spends (the service needs CopiesRequired and keeps one as the target); the FODDER k/N line reads k picks of this N, never the owned count.</summary>
        public static int SacrificeFodderNeeded() => Mathf.Max(0, CollectionEvolutionPreview.CopiesRequired - 1);
        public string SacrificeCountTextForTests => _duplicateSelector != null ? _duplicateSelector.transform.Find("DuplicateSelectorCopies")?.GetComponent<Text>()?.text : null;
        public void BeginSacrificeSelectionForTests() => BeginSacrificeSelection();
        public void SelectSacrificeSlotForTests(int slot) => SelectSacrificeSlot(slot);

        private void SelectSacrifice() { _selectedSacrificeCount = 1; RefreshDuplicateSelector(); }
        private void AutoSelectSacrifice()
        {
            if (_selectedCard == null) return;
            CardProgressionRecord record = CollectionProgression.FindRecordForTests(SaveManager.SaveData, _selectedCard.CardId);
            _selectedSacrificeCount = record != null && record.copyCount >= 2 ? 1 : 0;
            RefreshDuplicateSelector();
        }
        private void SelectSacrificeSlot(int slot)
        {
            CardProgressionRecord record = _selectedCard != null ? CollectionProgression.FindRecordForTests(SaveManager.SaveData, _selectedCard.CardId) : null;
            int owned = record != null ? record.copyCount : 0;
            if (slot <= SacrificeFodderNeeded() && owned >= slot + 1) _selectedSacrificeCount = (_selectedSacrificeCount == slot) ? slot - 1 : slot;
            RefreshDuplicateSelector();
        }

        private void RefreshDuplicateSelector()
        {
            if (_duplicateSelector == null || _selectedCard == null) return;
            CardProgressionRecord record = CollectionProgression.FindRecordForTests(SaveManager.SaveData, _selectedCard.CardId);
            int owned = record != null ? record.copyCount : 0;
            Text copies = _duplicateSelector.transform.Find("DuplicateSelectorCopies")?.GetComponent<Text>();
            if (copies != null) copies.text = StringTable.F("collectionpresenter_cards3d.copies_owned", "FODDER {0}/{1}  (one copy stays as the target)", _selectedSacrificeCount, SacrificeFodderNeeded());
            if (_duplicateTargetName != null) _duplicateTargetName.text = _selectedCard.DisplayName ?? string.Empty;
            if (_duplicateTargetArt != null && _c3dArt != null) { _duplicateTargetArt.sprite = _c3dArt.sprite; _duplicateTargetArt.enabled = _c3dArt.sprite != null; }
            bool can1 = owned >= 2 && SacrificeFodderNeeded() >= 1, can2 = owned >= 3 && SacrificeFodderNeeded() >= 2;
            if (_duplicateChoice != null) _duplicateChoice.interactable = can1;
            if (_duplicateSlot2 != null) _duplicateSlot2.interactable = can2;
            string none = StringTable.T("collectionpresenter_cards3d.no_spare_copy", "NO SPARE COPY"), sel = StringTable.T("collectionpresenter_cards3d.selected", "SELECTED"), tap = StringTable.T("collectionpresenter_cards3d.tap_to_choose", "TAP TO CHOOSE");
            if (_duplicateSlot1State != null) _duplicateSlot1State.text = !can1 ? none : _selectedSacrificeCount >= 1 ? sel : tap;
            if (_duplicateSlot2State != null) _duplicateSlot2State.text = !can2 ? none : _selectedSacrificeCount >= 2 ? sel : tap;
            if (_duplicateConfirm != null) _duplicateConfirm.interactable = can1 && _selectedSacrificeCount >= 1;
        }

        private void ConfirmSacrifice()
        {
            if (_selectedSacrificeCount < 1) return;
            if (_duplicateSelector != null) _duplicateSelector.SetActive(false);
            if (_duplicateConfirm != null) _duplicateConfirm.gameObject.SetActive(false);
            AttemptEvolve();
        }

        /// <summary>The skill text starts right of the compass medallion's arms (the measured label field began under them and cut the first letters).</summary>
        private static void InsetSkillLabel(Text label)
        {
            // Owner QA 2026-11-08: the skill lines were drawn straight over busy plate art. Each now sits on its own dark plate (alpha .8), Cinzel 22 px (best-fit only shrinks to the 18 px floor so a long line is never clipped).
            RectTransform r = label.rectTransform;
            r.anchorMin = new Vector2(SkillPlateX0 + 0.015f, 0.1f); r.anchorMax = new Vector2(SkillPlateX1 - 0.015f, 0.9f); r.offsetMin = r.offsetMax = Vector2.zero;
            label.font = HomeArtBoundLayout.CinzelRegular() ?? HomeArtBoundLayout.CinzelBold();
            label.fontSize = SkillTextSize; label.resizeTextForBestFit = true; label.resizeTextMinSize = 18; label.resizeTextMaxSize = SkillTextSize;
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate; label.alignment = TextAnchor.MiddleLeft;
            var go = new GameObject("SkillTextPlate", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(label.transform.parent, false);
            RectTransform pr = (RectTransform)go.transform;
            pr.anchorMin = new Vector2(SkillPlateX0, 0.06f); pr.anchorMax = new Vector2(SkillPlateX1, 0.94f); pr.offsetMin = pr.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>(); img.color = new Color(0.03f, 0.03f, 0.05f, SkillPlateAlpha); img.raycastTarget = false;
            go.transform.SetSiblingIndex(label.transform.GetSiblingIndex());      // under the text, over the row art
        }

        public const float SkillPlateAlpha = 0.8f, SkillPlateX0 = 0.25f, SkillPlateX1 = 0.89f;      // CR-633: the text plate and its text end before the row's right ornament (0.98 ran through it)
        public const int SkillTextSize = 22;

        /// <summary>A count that fits a requirement pill: thousands as K / M.</summary>
        private static string CompactCount(int value)
        {
            if (value < 1000) return value.ToString();
            if (value >= 1000000) return value >= 100000000 ? (value / 1000000).ToString() + "M" : (value / 1000000f).ToString("0.#") + "M";
            return value >= 100000 ? (value / 1000).ToString() + "K" : (value / 1000f).ToString("0.#") + "K";      // CR-607: 100K, not 100.2K: the count must fit the bar's right half
        }

        private void BuildPermitPill(Transform left)
        {
            Sprite pillSprite = EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/Wallet_Pill_Normal");
            var go = new GameObject("PermitPill", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(left, false);
            PlaceLocal((RectTransform)go.transform, C3dPermitLocal.x, C3dPermitLocal.y, C3dPermitLocal.z, C3dPermitLocal.w);
            Image img = go.GetComponent<Image>();
            img.sprite = pillSprite; img.preserveAspect = false; img.raycastTarget = false; img.enabled = pillSprite != null;
            Image icon = C3dFieldImage(go.transform, "Wallet_Pill_Normal", "icon_window", "PermitIcon", ChromeFields);
            icon.sprite = Resources.Load<Sprite>(EvolutionPermitSpritePath); icon.enabled = icon.sprite != null;
            Text label = DeckShellKit.AddFieldText(go.transform, "Wallet_Pill_Normal", "label", "Permits", 20, DeckShellKit.Ivory, true, TextAnchor.MiddleLeft, ChromeFields);
            label.gameObject.name = "PermitLabel";
            _permitPillText = DeckShellKit.AddFieldText(go.transform, "Wallet_Pill_Normal", "label", string.Empty, 20, DeckShellKit.Gold, true, TextAnchor.MiddleRight, ChromeFields);
            _permitPillText.gameObject.name = "PermitValue";
            // CR-605: "PERMITS8/8": both texts shared one measured field. Label left, the count right-aligned in its own rect, between the icon and the end cap.
            label.alignment = TextAnchor.MiddleLeft; PlateLabel.Fit(label, 16, 16); PlateLabel.Place(label, 0.31f, 0.12f, 0.66f, 0.88f); label.resizeTextForBestFit = false; label.fontSize = 16; label.horizontalOverflow = HorizontalWrapMode.Overflow; label.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16;      /* CR-1450: PERMITS on one line at 16 px (it wrapped to PERMI / TS) */      // CR-776: starts clear of the permit icon (it hid the P of PERMITS)      // CR-658 (P658): the "Permits" label floor 18 (it was 14)
            _permitPillText.alignment = TextAnchor.MiddleRight; PlateLabel.Fit(_permitPillText, 18, 18); PlateLabel.Place(_permitPillText, 0.66f, 0.12f, 0.82f, 0.88f);      // CR-607: ends before the pill's end cap, so "8/8" shows in full
            RefreshPermitPill();
        }

        /// <summary>The BURN menu: a dim that closes it and a small panel with the four burn paths (built once; its buttons are rebuilt per card in <see cref="RebuildDetailActions"/>).</summary>
        private void BuildBurnMenu()
        {
            var dim = new GameObject("Dim_BurnMenu", typeof(RectTransform), typeof(Image), typeof(Button));      // (named so no button of the screen but the BURN paths starts with "Burn")
            dim.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)dim.transform);
            Image dimImg = dim.GetComponent<Image>(); dimImg.color = new Color(0f, 0f, 0f, 0.55f); dimImg.raycastTarget = true;
            Button dimButton = dim.GetComponent<Button>(); dimButton.targetGraphic = dimImg; dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(CloseBurnMenu);
            _burnMenu = dim;
            var panel = new GameObject("Panel_BurnMenu", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(dim.transform, false);
            PlaceLocal((RectTransform)panel.transform, C3dBurnMenuBox.x, C3dBurnMenuBox.y, C3dBurnMenuBox.z, C3dBurnMenuBox.w);
            Image panelImg = panel.GetComponent<Image>();
            DeckShellKit.SkinPanel(panelImg, "C_GridPanel_FrameRing");
            panelImg.raycastTarget = true;      // a tap beside the four buttons stays on the menu
            _detailActionsRoot = panel.transform;
            dim.SetActive(false);
        }

        private void ToggleBurnMenu() { if (_burnMenu != null) _burnMenu.SetActive(!_burnMenu.activeSelf); }
        private void CloseBurnMenu() { if (_burnMenu != null) _burnMenu.SetActive(false); }

        // ------------------------------------------------------------------------------------------------ chips of the grid panel

        /// <summary>A chip plate that is a button; its label is the plate's own measured text field.</summary>
        private Text BuildChip(Transform parent, string name, string piece, Vector4 localBox, UnityEngine.Events.UnityAction onClick)
        {
            Image chip = C3dPlate(parent, name, piece, localBox, raycast: true);
            Button b = chip.gameObject.AddComponent<Button>();
            b.targetGraphic = chip; b.transition = Selectable.Transition.None;
            TouchTarget.Expand(chip);      // CR-522
            b.onClick.AddListener(onClick);
            Text label = DeckShellKit.AddFieldText(chip.transform, piece, "text", string.Empty, 22, DeckShellKit.Ivory);
            label.font = HomeArtBoundLayout.CinzelBold();
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        /// <summary>The Search chip IS the live search input: the kit plate carries the InputField, its text and its placeholder sit in the plate's measured text field.</summary>
        private InputField BuildSearchChip(Transform parent, string name, Vector4 localBox)
        {
            Image chip = C3dPlate(parent, name, "Chip_Search", localBox, raycast: true);
            PlateField f = PlateTextField.Load("Chip_Search", "text", DeckShellKit.Cards3DFields);
            Text text = NewInputText(chip.transform, "Text", f, Color.white, string.Empty);
            Text placeholder = NewInputText(chip.transform, "Placeholder", f, new Color(1f, 1f, 1f, 0.5f), "Search");
            InputField input = chip.gameObject.AddComponent<InputField>();
            input.targetGraphic = chip; input.transition = Selectable.Transition.None;
            input.textComponent = text; input.placeholder = placeholder;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 80;
            return input;
        }

        private static Text NewInputText(Transform parent, string name, PlateField f, Color color, string content)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(f.x0, 1f - f.y1); rt.anchorMax = new Vector2(f.x1, 1f - f.y0); rt.offsetMin = rt.offsetMax = Vector2.zero;
            Text t = go.GetComponent<Text>();
            t.font = BodyFont.Regular(); t.fontSize = 22; t.color = color; t.alignment = TextAnchor.MiddleLeft; t.supportRichText = false; t.raycastTarget = false;
            t.text = content;
            return t;
        }

        /// <summary>Class filter chip: All, then each class in turn.</summary>
        private void CycleClassFilter()
        {
            var values = new List<CardClass?> { null };
            foreach (CardClass c in (CardClass[])Enum.GetValues(typeof(CardClass))) values.Add(c);
            int i = values.FindIndex(v => v.Equals(_classFilter));
            _classFilter = values[(i + 1) % values.Count];
            RefreshCards3DChips();
            ApplySearchFilterSortAndRender();
        }

        private void RefreshCards3DChips()
        {
            if (_c3dFilter != null) _c3dFilter.text = _classFilter.HasValue ? _classFilter.Value.ToString() : "Filter";
            if (_c3dSort != null) _c3dSort.text = _sortMode == CollectionSortMode.NameAscending ? StringTable.T("collectionpresenter_cards3d.a_z", "A-Z") : _sortMode == CollectionSortMode.RarityDescending ? "Rarity" : "Sort";
        }

        // ------------------------------------------------------------------------------------------------ filling the columns

        private static string RarityFramePiece(int rarity) => rarity >= 7 ? "Frame_Rarity7_Radiant" : rarity == 6 ? "Frame_Rarity6_Crimson" : rarity == 5 ? "Frame_Rarity5_Amethyst" : rarity == 4 ? "Frame_Rarity4_Sapphire" : rarity == 3 ? "Frame_Rarity3_Emerald" : rarity == 2 ? "Frame_Rarity2_Copper" : "Frame_Rarity1_Iron";

        /// <summary>Swaps the rarity frame and re-fits it, its art window and the square figure render to it (the frames differ in size).</summary>
        private void ApplyFrame(int rarity)
        {
            string piece = RarityFramePiece(rarity);
            Sprite sp = C3dSprite(piece);
            _c3dFrameImg.sprite = sp; _c3dFrameImg.enabled = sp != null;
            Rect fr = FitInside(C3dFrameLocal, sp);
            PlaceLocal(_c3dFrameImg.rectTransform, fr.x, fr.y, fr.width, fr.height);
            PlateField f = PlateTextField.Load(piece, "art_window", DeckShellKit.Cards3DFields);
            const float tuck = 4f;      // the window runs 4 px under the frame's inner edge
            float wx = fr.x + f.x0 * fr.width - tuck, wy = fr.y + f.y0 * fr.height - tuck, ww = (f.x1 - f.x0) * fr.width + 2f * tuck, wh = (f.y1 - f.y0) * fr.height + 2f * tuck;
            PlaceLocal(_c3dWindowRect, wx, wy, ww, wh);
            float side = wh * 0.95f;      // the viewer renders a square: as tall as the window, centred; the window clips its sides
            _c3dFigureRect.sizeDelta = new Vector2(side, side);
        }

        /// <summary>CR-1498 (P1498 item 2): the standee FILLS the frame: scaled so its height is the window's height (head at the top, feet on the floor), up to 1.3 x the window width (the window clips the overhang), centred. A figure too wide for that stays at the 1.3 width limit. Anything that is not a standee keeps the stretched, contained picture.</summary>
        private void FillWindowWithStandee(Sprite standee)
        {
            if (_c3dArtRect == null || _c3dWindowRect == null) return;
            if (standee == null || standee.rect.width <= 0f || standee.rect.height <= 0f)
            {
                _c3dArtRect.anchorMin = Vector2.zero; _c3dArtRect.anchorMax = Vector2.one; _c3dArtRect.offsetMin = _c3dArtRect.offsetMax = Vector2.zero; return;
            }
            Vector2 win = _c3dWindowRect.rect.size;
            if (win.x <= 1f || win.y <= 1f) { _c3dArtRect.anchorMin = Vector2.zero; _c3dArtRect.anchorMax = Vector2.one; _c3dArtRect.offsetMin = _c3dArtRect.offsetMax = Vector2.zero; return; }
            float s = Mathf.Min(win.y / standee.rect.height, 1.3f * win.x / standee.rect.width);
            _c3dArtRect.anchorMin = _c3dArtRect.anchorMax = new Vector2(0.5f, 0f); _c3dArtRect.pivot = new Vector2(0.5f, 0f);
            _c3dArtRect.anchoredPosition = Vector2.zero; _c3dArtRect.sizeDelta = new Vector2(standee.rect.width * s, standee.rect.height * s);
        }

        /// <summary>The banner art, scaled to cover its window (no distortion), the visible band centred at <paramref name="focusY"/> (0 = top of the picture).</summary>
        private void CoverBanner(Sprite sp, float focusY)
        {
            _c3dBannerArt.sprite = sp; _c3dBannerArt.enabled = sp != null;
            if (sp == null || sp.rect.height <= 0f) return;
            float winW = C3dArtBannerLocal.z, winH = C3dArtBannerLocal.w, aspect = sp.rect.width / sp.rect.height;
            Transform bannerBackT = _c3dBannerArtRect.parent != null ? _c3dBannerArtRect.parent.Find("BannerBack") : null;
            Image bannerBackImg = bannerBackT != null ? bannerBackT.GetComponent<Image>() : null;
            bool whole = CardFaceArt.IsFace(sp);
            if (bannerBackImg != null) bannerBackImg.color = new Color(0.03f, 0.05f, 0.09f, whole ? 0f : 1f);
            if (whole)
            {   // CR-1498 (P1498 item 2): a figure is shown WHOLE (contained, standing on the window's bottom edge, centred) on no backing box: nothing of it is cut by the window and no dark rectangle ends against the title plate
                float s = Mathf.Min(winW / sp.rect.width, winH / sp.rect.height);
                float fw = sp.rect.width * s, fh = sp.rect.height * s;
                _c3dBannerArtRect.sizeDelta = new Vector2(fw, fh);
                _c3dBannerArtRect.anchoredPosition = new Vector2((winW - fw) * 0.5f, -(winH - fh));
                return;
            }
            float w = winW, h = w / aspect;
            if (h < winH) { h = winH; w = h * aspect; }
            _c3dBannerArtRect.sizeDelta = new Vector2(w, h);
            _c3dBannerArtRect.anchoredPosition = new Vector2((winW - w) * 0.5f, (h - winH) * Mathf.Clamp01(focusY));
        }

        private void RefreshCards3D(OwnedCardViewModel card)
        {
            if (_c3dFrameImg == null) return;
            if (card == null) { ClearCardDetail(); return; }
            Card resolved = EnsureCardDatabase()?.GetCard(card.CardId);
            PlayerProfile profile = SaveManager.SaveData;
            CardProgressionRecord record = profile != null && profile.UsesCollectionV1 ? CollectionProgression.FindRecordForTests(profile, card.CardId) : null;
            int step = record != null ? record.evolutionStep : card.EvolutionStep;

            // ---- the big card: the shared 3D viewer, or the 2D standee when the card has no baked model (then the painting when it has no standee either)
            ApplyFrame(card.Rarity);
            Sprite standee = CardFaceArt.StandingSprite(card.CardId) ?? CardFaceArt.FigureSprite(card.CardId);
            Sprite shown = standee ?? card.Art;
            _c3dArtRect.pivot = standee != null ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);      // a standee stands on the window's floor
            _c3dArt.sprite = shown; _c3dArt.preserveAspect = true;
            FillWindowWithStandee(standee);
            // CR-641: the standee (UI/Standees/Figures3D/<id>.png) leads: the live 3D figure rendered a tiny white silhouette in the 440 px window, so it is only the fallback for a card that has NO standee or figure image
            bool shown3D = standee == null && Application.isPlaying && _c3dViewer != null && _c3dViewer.Show(card.CardId, step);      // an EditMode capture has no live render: the 2D standee (or the art) must show then
            if (!shown3D && _c3dViewer != null) _c3dViewer.Clear();
            Debug.Log("[CARDPREVIEW] id=" + card.CardId + " shown=" + (shown3D ? "3d" : shown != null ? "2d" : "none"));      // CR-641
            if (shown == null) shown = C3dSprite("Icon_Help");
            _c3dArt.sprite = shown;
            _c3dArt.enabled = !shown3D && shown != null; _c3dArt.color = Color.white;      // the viewer's Clear re-enables the 2D image even when it has no sprite
            _c3dLevel.text = (record != null ? record.cardLevel : 1).ToString();
            Sprite classSprite = C3dSprite(card.Class.HasValue ? "Class_" + card.Class.Value : "Class_Empty") ?? C3dSprite("Class_Empty");
            _c3dClassImg.sprite = classSprite; _c3dClassImg.enabled = classSprite != null;
            _c3dStarsImg.fillAmount = Mathf.Clamp01(Mathf.Min(card.Rarity, 5) / 5f);
            _c3dStarCount.text = card.Rarity >= 6 ? "x" + card.Rarity : string.Empty;
            _c3dStarCount.gameObject.SetActive(card.Rarity >= 6);
            _c3dAtk.text = StringTable.F("collectionpresenter_cards3d.atk", "ATK  {0}", card.Attack);
            _c3dHp.text = StringTable.F("collectionpresenter_cards3d.hp", "HP  {0}", card.Health);
            Transform oldArrows = _c3dAtkRow != null ? _c3dAtkRow.Find("EvolvedStatArrow") : null;
            if (oldArrows != null) TransientUiDestroy.Discard(oldArrows.gameObject);
            oldArrows = _c3dHpRow != null ? _c3dHpRow.Find("EvolvedStatArrow") : null;
            if (oldArrows != null) TransientUiDestroy.Discard(oldArrows.gameObject);
            (int attackBonus, int healthBonus) = resolved != null ? EvolutionStatBonus.BonusFor(resolved.Attack, resolved.BaseHealth, card.EvolutionStep) : (0, 0);
            if (attackBonus > 0) AddStatArrow(_c3dAtkRow, new Vector2(C3dAtkRowLocal.z - 36f, C3dAtkRowLocal.w * 0.5f));
            if (healthBonus > 0) AddStatArrow(_c3dHpRow, new Vector2(C3dHpRowLocal.z - 36f, C3dHpRowLocal.w * 0.5f));

            // ---- the name banner, the art banner and the two skill rows
            _c3dTitle.text = card.DisplayName;
            Debug.Log("[CARDNAME] shown=" + card.CardId + " name=" + card.DisplayName);      // CR-651
            _c3dDesc.text = StringTable.F("collectionpresenter_cards3d.cost", "{0}   -   Cost {1}", card.Archetype, card.Cost);
            CoverBanner(card.Art ?? CardFaceArt.FigureSprite(card.CardId), 0f);      // CR-1450: the picture is aligned to the TOP of its window (focus 0.2 cut the head off)
            string skill = CardSkillCopy.Describe(resolved);
            _c3dSkillText1.text = string.IsNullOrEmpty(skill) ? "-" : skill;
            _c3dSkillIcon1.sprite = classSprite; _c3dSkillIcon1.enabled = classSprite != null;
            var lines = new List<string>();
            string lane = CardLaneHint.For(resolved);
            if (!string.IsNullOrEmpty(lane)) lines.Add(StringTable.F("collectionpresenter.suggested_lane", "Suggested lane: {0}", lane));
            if (resolved != null)
            {
                SkillTag tag = FormationSynergy.TagFor(resolved);
                if (tag != SkillTag.None) lines.Add(StringTable.F("collectionpresenter.synergy_tag", "Synergy tag: {0}", System.Text.RegularExpressions.Regex.Replace(tag.ToString(), "(?<=[a-z])(?=[A-Z])", " ")));
            }
            _c3dSkillText2.text = lines.Count > 0 ? string.Join("\n", lines) : "-";
            Sprite costIcon = C3dSprite("Cost_Diamond");
            _c3dSkillIcon2.sprite = costIcon; _c3dSkillIcon2.enabled = costIcon != null;

            // ---- the Evolve block: ATK / HP before and after, the step track, the requirement rows, the button and its status line
            (int curA, int curH) = resolved != null ? EvolutionStatAt(resolved, step) : (card.Attack, card.Health);
            (int nxtA, int nxtH) = resolved != null ? EvolutionStatAt(resolved, step + 1) : (card.Attack, card.Health);
            _c3dDeltaCur.text = StringTable.F("collectionpresenter_cards3d.atk_147", "ATK {0}  HP {1}", curA, curH);
            _c3dDeltaNext.text = StringTable.F("collectionpresenter_cards3d.atk_147", "ATK {0}  HP {1}", nxtA, nxtH);
            // CR-1070 (P1070): the preview after the green arrow reads as a gain: green when ATK or HP rises, ivory at the last step (no rich text: the skin hands text with a "<" back to its first face)
            bool gains = nxtA > curA || nxtH > curH;
            _c3dDeltaNext.color = gains ? new Color(0.48f, 0.9f, 0.5f, 1f) : DeckShellKit.Ivory;
            if (_c3dEvoArrow != null) _c3dEvoArrow.enabled = gains && _c3dEvoArrow.sprite != null;      // no green arrow when nothing changes

            for (int i = 0; i < C3dReqRows; i++) { _c3dNeed[i].text = string.Empty; _c3dNeedPill[i].text = string.Empty; _c3dHavePill[i].text = string.Empty; _c3dNeedPill[i].gameObject.SetActive(false); _c3dHavePill[i].gameObject.SetActive(false); _c3dReqRow[i].SetActive(false); }
            for (int i = 0; i < _c3dTrackGems.Length; i++) _c3dTrackGems[i].enabled = record != null && step >= i && _c3dTrackGems[i].sprite != null;
            bool canEvolve = false, atMaxStep = false;
            string status = string.Empty;
            _c3dStepLabel.text = string.Empty;
            _evolveCostLabel = null;
            if (record != null)
            {
                int rarity = ResolveRarity(card.CardId);
                CollectionEvolutionPreview.Result ev = CollectionEvolutionPreview.Evaluate(profile, card.CardId, rarity);
                _c3dStepLabel.text = StringTable.F("collectionpresenter_cards3d.step", "STEP {0} / {1}", ev.Step, ev.MaxStep);
                bool atMax = ev.Step >= ev.MaxStep; atMaxStep = atMax;
                _evolveCostLabel = atMax ? StringTable.T("collectionpresenter.evolve_max_step", "Evolve (max step)") : FormatEvolveButtonLabel(profile, rarity, record.evolutionStep);
                if (!atMax)
                {
                    var rows = new List<(string name, int have, int need, Sprite icon)>
                    {
                        ("Copies", ev.Copies, ev.CopiesNeeded, shown ?? C3dSprite("Icon_Help")),
                        ("Gold", ev.GoldHave, ev.GoldDue, CurrencyIcons.Get(CurrencyKind.Gold, 64f)),
                    };
                    if (ev.SacrificeNeeded > 0) rows.Add(("Credit", ev.SacrificeHave, ev.SacrificeNeeded, Resources.Load<Sprite>(DuplicateCreditSpritePath)));
                    if (ev.PermitNeeded) rows.Add(("Permit", ev.PermitHave, 1, Resources.Load<Sprite>(EvolutionPermitSpritePath)));
                    for (int i = 0; i < rows.Count && i < C3dReqRows; i++)
                    {
                        bool ok = rows[i].have >= rows[i].need;
                        _c3dReqRow[i].SetActive(true);
                        string count = CompactCount(rows[i].have) + "/" + CompactCount(rows[i].need);      // at most "999.9K/999.9K"-class lengths: compact K / M, one decimal
                        _c3dNeed[i].text = rows[i].name; _c3dNeed[i].color = DeckShellKit.Ivory;
                        _c3dNeedPill[i].text = ok ? string.Empty : count; _c3dHavePill[i].text = ok ? count : string.Empty;
                        _c3dNeedPill[i].gameObject.SetActive(!ok); _c3dHavePill[i].gameObject.SetActive(ok);      // R4 audit: only the pill that carries the count is live, so the two same-rect fields never overlap
                        _c3dNeedPill[i].color = Color.white; _c3dHavePill[i].color = Color.white;
                        _c3dReqIcon[i].sprite = rows[i].icon; _c3dReqIcon[i].enabled = rows[i].icon != null;
                    }
                }
                canEvolve = ev.CanEvolve && !atMax;
                status = canEvolve ? _evolveCostLabel : ev.Reason;
                if (canEvolve && ev.Step + 1 == EvolutionStatBonus.BonusStep) status += "   -   " + StringTable.T("collectionpresenter.step_3_1_to_the_weaker_stat", "Step 3: +1 to the weaker stat");
            }
            _c3dEvolveButton.interactable = canEvolve;
            _c3dEvolveImage.sprite = C3dSprite(canEvolve ? "Evolution_Button_Gold" : "Evolution_Button_Silver");
            _c3dEvolveLabel.text = StringTable.T("collectionpresenter_cards3d.evolve", "EVOLVE");
            _c3dEvolveLabel.color = canEvolve ? new Color(0.18f, 0.1f, 0.03f, 1f) : new Color(0.93f, 0.92f, 0.9f, 1f);      // readable on both the gold and the silver plate
            // a clear UPGRADE / EVOLVE state on the status line: READY (green), LOCKED by a real shortage (amber), MAX STEP (gold)
            string stateTag = record == null ? string.Empty : canEvolve ? StringTable.T("collectionpresenter_cards3d.ready", "READY") : atMaxStep ? StringTable.T("collectionpresenter_cards3d.max_step", "MAX STEP") : StringTable.T("collectionpresenter_cards3d.locked", "LOCKED");
            _detailStatusText.text = stateTag.Length > 0 && !string.IsNullOrEmpty(status) ? stateTag + "  -  " + status : stateTag + status;
            _detailStatusText.color = canEvolve ? new Color(0.55f, 0.92f, 0.55f) : atMaxStep ? DeckShellKit.Gold : new Color(0.95f, 0.82f, 0.55f);
            RefreshCards3DChips();
            RefreshCardSkillPanel(card.CardId);
        }

        /// <summary>No card selected (an empty collection, or the screen just built): the columns show no figure, no text and a disabled EVOLVE.</summary>
        private void ClearCardDetail()
        {
            if (_c3dFrameImg == null) return;
            if (_c3dViewer != null) _c3dViewer.Clear();
            _c3dArt.sprite = null; _c3dArt.enabled = false;      // the viewer's Clear re-enables the 2D image even when it has no sprite
            _c3dBannerArt.sprite = null; _c3dBannerArt.enabled = false;
            foreach (Text t in new[] { _c3dTitle, _c3dDesc, _c3dAtk, _c3dHp, _c3dSkillText1, _c3dSkillText2, _c3dDeltaCur, _c3dDeltaNext, _c3dStepLabel, _detailStatusText }) if (t != null) t.text = string.Empty;
            _c3dLevel.text = "1";
            _c3dStarsImg.fillAmount = 0f;
            _c3dClassImg.enabled = false; _c3dSkillIcon1.enabled = false; _c3dSkillIcon2.enabled = false;
            for (int i = 0; i < C3dReqRows; i++) _c3dReqRow[i].SetActive(false);
            for (int i = 0; i < _c3dTrackGems.Length; i++) _c3dTrackGems[i].enabled = false;
            _evolveCostLabel = null;
            _c3dEvolveButton.interactable = false;
            _c3dEvolveImage.sprite = C3dSprite("Evolution_Button_Silver");
            _c3dEvolveLabel.color = new Color(0.93f, 0.92f, 0.9f, 1f);
            if (_c3dBurnButton != null) _c3dBurnButton.gameObject.SetActive(false);
        }

        private static (int attack, int health) EvolutionStatAt(Card card, int step)
        {
            (int a, int h) = EvolutionStatBonus.BonusFor(card.Attack, card.BaseHealth, step);      // CR-1988: the bonus is on the BASE, then the multiplier
            return (card.Attack + a, HealthMultiplier.Apply(card.BaseHealth + h));
        }

        // ------------------------------------------------------------------------------------------------ text split, kept as public layout helpers

        /// <summary>The detail text field of the frame (x 0.10-0.908, y 0.64-0.78 of the piece), inset by <see cref="DetailTextInset"/> each side and cut into a name band (top) and a description band (below).</summary>
        public const float DetailTextInset = 0.045f, DetailNameShare = 0.28f, DetailTextBelow = 0.03f;
        public const string EvolutionPermitSpritePath = "UI/EvolutionIcons/EvolutionPermit_128";
        public const string DuplicateCreditSpritePath = "UI/EvolutionIcons/DuplicateCredit_128";
        public static void SplitDetailField(RectTransform name, RectTransform desc)
        {
            float x0 = name.anchorMin.x + DetailTextInset, x1 = name.anchorMax.x - DetailTextInset, yMin = name.anchorMin.y - DetailTextBelow, yMax = name.anchorMax.y;      // the field grows a little downward (the stat cells start at 0.8225): room for a four-line skill at 18 px
            float cut = yMax - (yMax - yMin) * DetailNameShare;
            name.anchorMin = new Vector2(x0, cut); name.anchorMax = new Vector2(x1, yMax); name.offsetMin = name.offsetMax = Vector2.zero;
            desc.anchorMin = new Vector2(x0, yMin); desc.anchorMax = new Vector2(x1, cut); desc.offsetMin = desc.offsetMax = Vector2.zero;
        }
    }
}
