using System;
using System.Collections.Generic;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-125: the rects (1920x1080, top-left origin) of the Avatar screen on the 3D kit. Plain data so a test can prove they stay in the safe area and never overlap.</summary>
    public static class Avatar3DLayout
    {
        public static readonly Rect Safe = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);
        public static readonly Rect Strip = Rect.MinMaxRect(48f, 262f, 208f, 1040f);                  // collected cards, scrolls (below the active-avatar emblem)
        // CR-155: measured from 01_Avatar_ApprovedReference.png (1672x941, x 1.1483). Mock px -> 1920x1080 px in the comments.
        public static readonly Rect StoryPill = Rect.MinMaxRect(1389f, 32f, 1669f, 108f);               // mock (1210,25)-(1455,77): the STORY pill, top centre-right
        public static readonly Rect CloseButton = Rect.MinMaxRect(1782f, 32f, 1852f, 102f);             // mock (1552,28)-(1613,88): the close X, top right
        public static readonly Rect Emblem = Rect.MinMaxRect(88f, 152f, 168f, 232f);      // P2535: smaller and lower: the caption above it clears the Back button and the hero head                    // mock (22,240)-(95,430): the active-avatar emblem, left, above the card strip
        public static readonly Rect EmblemLabel = Rect.MinMaxRect(48f, 128f, 208f, 150f);               // "ACTIVE AVATAR" under it
        public static readonly Rect NamePlate = Rect.MinMaxRect(552f, 905f, 928f, 1010f);               // mock (470,570)-(905,745): the name plate under the figure (a Plate_Wide piece)
        public static readonly Rect ManagePill = Rect.MinMaxRect(1300f, 934f, 1620f, 1048f);            // mock (1100,797)-(1485,868): the MANAGE pill under the Overview panel, on every tab
        public static readonly Rect FigureBox = Rect.MinMaxRect(212f, 220f, 672f, 840f);             // approved portrait rect
        public static readonly Rect NameLine = Rect.MinMaxRect(605f, 940f, 875f, 985f);              // inside the name plate (Plate_Wide label field)
        public static readonly Rect CosmeticLine = Rect.MinMaxRect(225f, 1011f, 930f, 1048f);      // below the name plate; never shares its 905..1010 band. CR-754 (P754): 37 px tall (was 30) so the note can wrap to two lines of 18 px; the layout's safe bottom is 1048
        public static readonly Rect NoticeLine = Rect.MinMaxRect(940f, 986f, 1290f, 1046f);      // CR-197b: right of the name plate, above the safe bottom
        /// <summary>The tall Overview panel (Panel_Overview_Tall 613x956 at scale 0.85) and its four tab sockets (TabSocket_n at scale 0.8): one section is shown at a time.</summary>
        public static readonly Rect OverviewPanel = Rect.MinMaxRect(680f, 160f, 1720f, 860f);       // approved stats rect
        public static readonly Rect TabColumn = Rect.MinMaxRect(1728f, 150f, 1872f, 590f);
        public const float PanelScale = 0.85f, TabScale = 0.8f, TabPitch = 110f;
        /// <summary>The section body inside the panel, below the four stat sockets (INFO uses the panel's own measured fields instead).</summary>
        public static readonly Rect SectionBody = Rect.MinMaxRect(1262f, 520f, 1660f, 900f);
        /// <summary>SPELLS, DECK and BONUSES draw on a plain cover over the panel's INFO furniture (header plate, four rings, two bars), so their body starts near the panel top.</summary>
        public static readonly Rect SectionBodyTall = Rect.MinMaxRect(900f, 214f, 1500f, 846f);      // P2528 (owner round 4): the section body is centred in the panel (it sat in the right third with the baked INFO furniture showing to its left)
        public static readonly Rect SectionCover = Rect.MinMaxRect(680f, 160f, 1720f, 860f);
        /// <summary>AVFIX: SPELLS / DECK / BONUSES sit in a Panel_Big frame (the Avatar3DV1 kit piece, built from sub-rects so no ornament is stretched) drawn inside the Overview panel rect at 0.65 of its art scale; SectionInner is the free area inside the frame ornaments.</summary>
        public static readonly Rect SectionFrame = Rect.MinMaxRect(698f, 184f, 1702f, 836f);
        public static readonly Rect SectionInner = Rect.MinMaxRect(764f, 244f, 1636f, 776f);
        public const float FrameScale = 0.65f;      // P2535: the cover is EXACTLY the baked panel rect (OverviewPanel): no frame fragments of the painted panel show around it on SPELLS / DECK / BONUSES
        public const string PanelPiece = "Panel_Overview_Tall", Fields = "UI/plate_text_fields_avatar3dv1";
        public const float StripSlotW = 150f, StripSlotH = 248f, StripPitch = 258f;
        public const float SocketSize = 60f, SocketPitch = 70f;
        public const float DeckSlotW = 62f, DeckSlotH = 100f, DeckPitch = 66f;
        public const string Root = "Avatar3DLayer", DecorRoot = "Avatar3DDecor", FigureName = "Avatar3DFigure", StripName = "Avatar3DStrip", CosmeticName = "AvatarCosmeticNote", NoticeName = "AvatarNotice";

        public static Rect[] MajorRegions => new[] { Strip, FigureBox, NamePlate, CosmeticLine, OverviewPanel, TabColumn, StoryPill, CloseButton, Emblem, ManagePill };
    }

    public partial class AvatarPresenter
    {
        private const string KitFolder3D = "UI/Avatar3DV1/pieces/";
        private const string HeroBackdropResource = "UI/Avatar/Runtime/Avatar_HeroOnly_Backdrop_1920x1080";
        private Image _figureImage;
        private Text _nameLine, _noticeLine;
        private readonly List<KeyValuePair<AvatarAppearance.StripSlot, Image>> _stripFrames = new List<KeyValuePair<AvatarAppearance.StripSlot, Image>>();
        private readonly Dictionary<string, bool> _figureExists = new Dictionary<string, bool>();

        /// <summary>Legacy layers hidden when the 3D layer is on (listed so a reviewer can see exactly what the change retires).</summary>
        public static readonly string[] LegacyLayersHidden =
        {
            StringTable.T("avatarpresenter_kit3d.backdropmirror_the_mirrored_strip_of", "BackdropMirror (the mirrored strip of the shifted kit backdrop)"), StringTable.T("avatarpresenter_kit3d.avatarstorywell_portal_bust_mask_edg", "AvatarStoryWell (portal bust mask, edge ring and story copy)"), "AvatarLaneScrim",
            "LevelMedallion + LevelMedallionText (old kit medallion)", StringTable.T("avatarpresenter_kit3d.bonusesplate_spellrowlabelplate_rule", "BonusesPlate, SpellRowLabelPlate/Rule, DeckStripLabelPlate/Rule, SynergyTitlePlate/Rule (dark plates and gold rules)"),
            StringTable.T("avatarpresenter_kit3d.ring_the_six_old_spell_orb_rings", "Ring (the six old spell orb rings)"), StringTable.T("avatarpresenter_kit3d.panel_big_x2_and_the_six_socket_roun", "Panel_Big x2 and the six Socket_Round row (replaced by the tall Overview panel with four tabs; AvatarLevel, CombatStats and AvatarFeaturedCard keep their objects but are disabled, their lines are rows of the panel)"), "the Avatar_Backdrop_Clean kit backdrop and its 380 px shift (replaced by the approved hero-only backdrop)",
        };

        private bool FigureExists(string path)
        {
            if (_figureExists.TryGetValue(path, out bool known)) return known;
            bool ok = Resources.Load<Texture2D>(path) != null;
            _figureExists[path] = ok;
            return ok;
        }

        private static Sprite Piece3D(string name) => EmpireSpriteLoader.Load(KitFolder3D + name);

        /// <summary>The 3D layer is used only when its art is really there (panel, slot, pill and the approved backdrop); otherwise the screen keeps the previous layout.</summary>
        public static bool Kit3DReady() =>
            Resources.Load<Texture2D>(KitFolder3D + "Panel_Big") != null && Resources.Load<Texture2D>(KitFolder3D + "CardSlot_Empty") != null
            && Resources.Load<Texture2D>(KitFolder3D + "Pill_Manage") != null && Resources.Load<Texture2D>(HeroBackdropResource) != null;

        private static Sprite _ladyFigure;
        /// <summary>The lady without her own plinth: the piece is a statue on a small dais, and the backdrop already has the dais, so only the figure above the plinth is used.</summary>
        public static Sprite LadyFigureSprite()
        {
            if (_ladyFigure != null) return _ladyFigure;
            Texture2D tex = Resources.Load<Texture2D>(AvatarAppearance.LadyResource);
            if (tex == null) return null;
            float keep = Mathf.Round(tex.height * 0.80f);                                              // rows above the plinth (the plinth starts about 80 percent down)
            _ladyFigure = Sprite.Create(tex, new Rect(0f, tex.height - keep, tex.width, keep), new Vector2(0.5f, 0f), 100f, 0u, SpriteMeshType.FullRect);
            _ladyFigure.name = "Avatar_Lady_Figure";
            return _ladyFigure;
        }

        private Sprite SpriteForLook(AvatarAppearance.Look look) =>
            look.Kind == AvatarAppearance.Kind.Lady ? LadyFigureSprite() : EmpireSpriteLoader.Load(look.Resource);

        private static Image Img3D(Transform parent, string name, Sprite s, Rect r, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image im = go.GetComponent<Image>(); im.sprite = s; im.raycastTarget = raycast; im.preserveAspect = true; im.enabled = s != null;
            SetPx(im.rectTransform, r.xMin, r.yMin, r.xMax, r.yMax);
            return im;
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++) { Transform t = Find(root.GetChild(i), name); if (t != null) return t; }
            return null;
        }

        private static void Hide(Transform root, string name) { Transform t = Find(root, name); if (t != null) t.gameObject.SetActive(false); }

        private static void Place(Transform root, string name, Rect r, TextAnchor? anchor = null, int? size = null)
        {
            Transform t = Find(root, name);
            if (t == null) return;
            SetPx((RectTransform)t, r.xMin, r.yMin, r.xMax, r.yMax);
            Text tx = t.GetComponent<Text>();
            if (tx != null) { if (anchor.HasValue) tx.alignment = anchor.Value; if (size.HasValue) tx.fontSize = size.Value; }
        }

        /// <summary>Rebuilds the VISUAL layer on the Avatar3DV1 kit after the body is built: same data, same names, same routes; legacy layers hidden (see <see cref="LegacyLayersHidden"/>).</summary>
        private void Apply3DKit(PlayerProfile profile)
        {
            Transform canvas = _canvasObj.transform;
            Transform body = Find(canvas, "AvatarBody");
            if (body == null) return;

            // the approved hero-only backdrop, full screen, no shift (it already has the portal ring and the dais)
            Transform backdropT = canvas.Find("Background");
            Image backdrop = backdropT != null ? backdropT.GetComponent<Image>() : null;
            if (backdrop != null)
            {
                backdrop.sprite = EmpireSpriteLoader.Load(HeroBackdropResource); backdrop.color = Color.white; backdrop.preserveAspect = false;
                backdrop.rectTransform.anchorMin = Vector2.zero; backdrop.rectTransform.anchorMax = Vector2.one; backdrop.rectTransform.offsetMin = backdrop.rectTransform.offsetMax = Vector2.zero;
            }
            foreach (string legacy in new[] { "BackdropMirror", "AvatarStoryWell", "AvatarLaneScrim", "LevelMedallion", "LevelMedallionText", "BonusesPlate", "SpellRowLabelPlate", "SpellRowLabelRule",
                "DeckStripLabelPlate", "DeckStripLabelRule", "SynergyTitlePlate", "SynergyTitleRule" })
                Hide(canvas, legacy);
            foreach (Transform t in body.GetComponentsInChildren<Transform>(true)) if (t.name == "Ring") t.gameObject.SetActive(false);

            // decor (the tall Overview panel, the section sockets) sits BEHIND the body's texts
            var decor = new GameObject(Avatar3DLayout.DecorRoot, typeof(RectTransform));
            decor.transform.SetParent(canvas, false);
            UISharedFoundation.StretchFull((RectTransform)decor.transform);
            decor.transform.SetSiblingIndex(body.GetSiblingIndex());
            _overviewPanelImage = Img3D(decor.transform, "OverviewPanel3D", Piece3D(Avatar3DLayout.PanelPiece), Avatar3DLayout.OverviewPanel); _overviewPanelImage.preserveAspect = false;
            BuildOverviewSections(decor.transform, body, profile);
            BuildAvatarTabs(decor.transform);
            BuildAvatarChrome(decor.transform, body);
            ShowAvatarTab(_avatarTab);

            BuildFigureAndStrip(profile);
            // The tab sections live INSIDE the body (readers and tests find them there), so the body stays alive and only the legacy children that no section owns are retired.
            // (Deactivating the whole body hid every section: the blank INFO, SPELLS, DECK and BONUSES panels.) SetSummaryVisible switches the body off while the summary is on top.
            RetireLegacyBodyChildren(body);
        }

        private void RetireLegacyBodyChildren(Transform body)
        {
            var owned = new HashSet<GameObject>();
            foreach (List<GameObject> list in _avatarSections) foreach (GameObject g in list) if (g != null) owned.Add(g);
            for (int i = 0; i < body.childCount; i++)
            {
                GameObject child = body.GetChild(i).gameObject;
                if (!owned.Contains(child)) child.SetActive(false);
            }
        }

        // ---- WH-54: the tall Overview panel with four tabs (INFO, SPELLS, DECK, BONUSES). Only one section is drawn at a time; every text owns one measured rect inside the panel.
        private int _avatarTab;
        private Image _overviewCover, _overviewPanelImage;
        private Text _infoHeader; private string _infoHeaderBase = string.Empty;
        private readonly List<GameObject>[] _avatarSections = { new List<GameObject>(), new List<GameObject>(), new List<GameObject>(), new List<GameObject>() };
        private readonly List<KeyValuePair<Image, int>> _avatarTabImages = new List<KeyValuePair<Image, int>>();
        private static readonly string[] AvatarTabNames = { "INFO", "SPELLS", "DECK", "BONUSES" };

        private static Rect PanelFieldPx(string field)
        {
            PlateField f = PlateTextField.Load(Avatar3DLayout.PanelPiece, field, Avatar3DLayout.Fields);
            Rect p = Avatar3DLayout.OverviewPanel;
            // the field file is top-left origin (y0 is the TOP edge): CR-155 found the old (1 - y) flip mirrored every panel text about the panel's centre
            return Rect.MinMaxRect(p.xMin + f.x0 * p.width, p.yMin + f.y0 * p.height, p.xMin + f.x1 * p.width, p.yMin + f.y1 * p.height);
        }

        private static void FitText(Text t, int max, bool wrap = true)
        {
            if (t == null) return;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = max;
        }

        /// <summary>Puts an existing body object in a section and gives its text a measured rect (wrapped, best-fit, 18 px minimum).</summary>
        private void PlaceInSection(Transform body, string name, Rect r, int section, int fontMax, TextAnchor anchor)
        {
            Transform t = Find(body, name);
            if (t == null) return;
            SetPx((RectTransform)t, r.xMin, r.yMin, r.xMax, r.yMax);
            Text tx = t.GetComponent<Text>();
            if (tx != null) { tx.enabled = true; tx.alignment = anchor; FitText(tx, fontMax); }
            _avatarSections[section].Add(t.gameObject);
        }

        private Text NewSectionText(Transform body, string name, string text, Rect r, int section, int fontMax, TextAnchor anchor, Color color, bool bold = false)
        {
            Text t = SummaryText(body, name, text, fontMax, anchor, color, r.xMin, r.yMin, r.xMax, r.yMax, bold);
            FitText(t, fontMax);
            _avatarSections[section].Add(t.gameObject);
            return t;
        }

        public const string DeckNameLabelName = "DeckNameLabel", EditDeckButtonName = "Btn_EditDeck";
        /// <summary>Set by the host (HomePagePresenter.OpenAvatar) to open the Deck Builder; without it the EDIT DECK button is shown dimmed and inert (like the STORY pill).</summary>
        private Action _onOpenDeckBuilder;
        private Button _editDeckButton;
        private Image _editDeckImage;
        /// <summary>BTNFIX: the host assigns this AFTER Initialize built the screen, so the button used to be built as dimmed and inert for ever (EDIT DECK did nothing). The setter now arms the existing button.</summary>
        public Action OnOpenDeckBuilder { get => _onOpenDeckBuilder; set { _onOpenDeckBuilder = value; RefreshEditDeckButton(); } }

        private void RefreshEditDeckButton()
        {
            if (_editDeckButton == null || _editDeckImage == null) return;
            bool ok = _onOpenDeckBuilder != null;
            _editDeckButton.interactable = ok; _editDeckImage.raycastTarget = true; _editDeckImage.color = ok ? Color.white : new Color(1f, 1f, 1f, 0.55f);
        }

        /// <summary>The deck name and the EDIT DECK button at the bottom of the DECK tab's panel.</summary>
        private void BuildDeckFooter(Transform body, Rect body0, float footerH)
        {
            Font font = HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : MyriadOfDragons.UI.BodyFont.Regular();
            Color ivory = new Color(0.95f, 0.9f, 0.79f), gold = new Color(0.86f, 0.72f, 0.38f);
            float top = body0.yMax - footerH;
            Text nm = NewSectionText(body, DeckNameLabelName, StringTable.T("avatarpresenter_kit3d.deck_name", "Battle Deck"), Rect.MinMaxRect(body0.xMin, top + 6f, body0.xMax, top + 44f), 2, 26, TextAnchor.MiddleCenter, gold, true);
            nm.font = font;      // P2526 (owner round 4, 18): the section already carries the heading "BATTLE DECK n" above the cards; this second "Battle Deck" label under them was a duplicate title
            nm.enabled = false;
            float bw = 240f, bh = 66f, bx = body0.center.x - bw * 0.5f, by = body0.yMax - bh - 6f;
            var go = new GameObject(EditDeckButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(body, false);
            Image im = go.GetComponent<Image>(); im.sprite = Piece3D("Pill_Manage"); im.preserveAspect = true; im.raycastTarget = true; im.enabled = im.sprite != null;
            SetPx(im.rectTransform, bx, by, bx + bw, by + bh);
            Button b = go.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None;
            _editDeckButton = b; _editDeckImage = im;
            b.onClick.AddListener(() => { if (_onOpenDeckBuilder != null) NavigateAway(_onOpenDeckBuilder); });
            RefreshEditDeckButton();
            var lg = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lg.transform.SetParent(go.transform, false);
            Text lt = lg.GetComponent<Text>(); lt.font = font; lt.text = StringTable.T("avatarpresenter_kit3d.edit_deck", "EDIT DECK"); lt.fontSize = 24; lt.fontStyle = FontStyle.Bold; lt.alignment = TextAnchor.MiddleCenter; lt.color = ivory; lt.raycastTarget = false; FitText(lt, 24, false);
            PlateField pf = PlateTextField.Load("Pill_Manage", "label", Avatar3DLayout.Fields);
            var rt = lt.rectTransform; rt.anchorMin = new Vector2(pf.x0, 1f - pf.y1); rt.anchorMax = new Vector2(pf.x1, 1f - pf.y0); rt.offsetMin = rt.offsetMax = Vector2.zero;
            _avatarSections[2].Add(go);
        }

        private static Sprite Sub(Texture2D t, int x0, int y0, int x1, int y1)
        {
            // source rects are top-left origin (the numbers read off Panel_Big.png)
            float k = t.width / 816f;      // the numbers are read off the 816 x 388 source PNG; the imported texture may be smaller
            var sp = Sprite.Create(t, new Rect(Mathf.Round(x0 * k), Mathf.Round(t.height - y1 * k), Mathf.Round((x1 - x0) * k), Mathf.Round((y1 - y0) * k)), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
            sp.name = "Panel_Big_Sub";
            return sp;
        }

        private static void FramePiece(Transform parent, string name, Sprite sp, float l, float t, float r, float b)
        {
            Image im = Img3D(parent, name, sp, Rect.MinMaxRect(l, t, r, b));
            im.preserveAspect = false;
        }

        /// <summary>The frame of the SPELLS / DECK / BONUSES panel: marble fill, four plain edge bars stretched along their length, four corner ornaments and four centre diamonds at native proportions (nothing ornamental is stretched).</summary>
        private Image BuildSectionFrame(Transform decor)
        {
            Image holder = Img3D(decor, "OverviewCover3D", null, Rect.MinMaxRect(0f, 0f, 1920f, 1080f));
            holder.enabled = false; holder.raycastTarget = false;
            Texture2D tex = Resources.Load<Texture2D>(KitFolder3D + "Panel_Big");
            Transform h = holder.transform;
            Rect f = Avatar3DLayout.SectionFrame;
            if (tex == null)
            {   // no art: a plain dark panel with a gold edge keeps the tabs readable
                Image flat = Img3D(h, "FrameFlat", null, f); flat.enabled = true; flat.color = new Color(0.075f, 0.10f, 0.09f, 1f);
                var e = flat.gameObject.AddComponent<Outline>(); e.effectColor = new Color(0.86f, 0.72f, 0.38f, 0.95f); e.effectDistance = new Vector2(3f, -3f);
                return holder;
            }
            float s = Avatar3DLayout.FrameScale;
            float cw = 97f * s, ch = 87f * s;           // corner crop 97 x 87 source px
            float bandH = 52f * s, bandW = 60f * s;      // plain edge band thickness (source 52 / 60 px)
            Image fill = Img3D(h, "FrameFill", Sub(tex, 125, 100, 691, 285), Rect.MinMaxRect(f.xMin + bandW, f.yMin + bandH, f.xMax - bandW, f.yMax - bandH)); fill.preserveAspect = false;
            fill.color = new Color(0.62f, 0.62f, 0.62f, 1f);      // the marble is bright for text: a darker tint
            Rect inn = Avatar3DLayout.SectionInner;
            Image scrim = Img3D(h, "FrameScrim", null, Rect.MinMaxRect(inn.xMin - 8f, inn.yMin - 8f, inn.xMax + 8f, inn.yMax + 8f)); scrim.enabled = true; scrim.preserveAspect = false; scrim.color = new Color(0.02f, 0.03f, 0.03f, 0.5f);
            // edge bars (plain band samples, stretched along the edge; the diamonds are drawn over their middles)
            FramePiece(h, "FrameTop", Sub(tex, 135, 38, 255, 90), f.xMin + cw - 2f, f.yMin, f.xMax - cw + 2f, f.yMin + bandH);
            FramePiece(h, "FrameBottom", Sub(tex, 135, 298, 255, 350), f.xMin + cw - 2f, f.yMax - bandH, f.xMax - cw + 2f, f.yMax);
            FramePiece(h, "FrameLeft", Sub(tex, 28, 126, 88, 150), f.xMin, f.yMin + ch - 2f, f.xMin + bandW, f.yMax - ch + 2f);
            FramePiece(h, "FrameRight", Sub(tex, 728, 126, 788, 150), f.xMax - bandW, f.yMin + ch - 2f, f.xMax, f.yMax - ch + 2f);
            // corners
            FramePiece(h, "FrameCornerTL", Sub(tex, 28, 38, 125, 125), f.xMin, f.yMin, f.xMin + cw, f.yMin + ch);
            FramePiece(h, "FrameCornerTR", Sub(tex, 691, 38, 788, 125), f.xMax - cw, f.yMin, f.xMax, f.yMin + ch);
            FramePiece(h, "FrameCornerBL", Sub(tex, 28, 263, 125, 350), f.xMin, f.yMax - ch, f.xMin + cw, f.yMax);
            FramePiece(h, "FrameCornerBR", Sub(tex, 691, 263, 788, 350), f.xMax - cw, f.yMax - ch, f.xMax, f.yMax);
            // centre diamonds (source: top 265..545 x 4..100, bottom 265..545 x 290..384, sides 92 x 96)
            float cx = f.center.x, cy = f.center.y;
            float dw = 280f * s, dh = 96f * s, sw = 92f * s, sh = 96f * s;
            float topY = f.yMin - (38f - 4f) * s, botY = f.yMax - (350f - 290f) * s;
            FramePiece(h, "FrameDiamondTop", Sub(tex, 265, 4, 545, 100), cx - dw * 0.5f, topY, cx + dw * 0.5f, topY + dh);
            FramePiece(h, "FrameDiamondBottom", Sub(tex, 265, 290, 545, 384), cx - dw * 0.5f, botY, cx + dw * 0.5f, botY + 94f * s);
            FramePiece(h, "FrameDiamondLeft", Sub(tex, 4, 146, 96, 242), f.xMin - (28f - 4f) * s, cy - sh * 0.5f, f.xMin - (28f - 4f) * s + sw, cy + sh * 0.5f);
            FramePiece(h, "FrameDiamondRight", Sub(tex, 720, 146, 812, 242), f.xMax + (812f - 788f) * s - sw, cy - sh * 0.5f, f.xMax + (812f - 788f) * s, cy + sh * 0.5f);
            return holder;
        }

        private void BuildOverviewSections(Transform decor, Transform body, PlayerProfile profile)
        {
            Color ivory = new Color(0.95f, 0.9f, 0.79f), gold = new Color(0.86f, 0.72f, 0.38f);
            foreach (var l in _avatarSections) l.Clear();
            // AVFIX: SPELLS / DECK / BONUSES get their own ornate frame (the INFO panel is switched off on those tabs, so none of its furniture shows)
            _overviewCover = BuildSectionFrame(decor);

            // ---- INFO (section 0): header = the avatar's name and title, four rings with the equipped spells (3D objects), two bars, the next-reward panel
            Rect hdr = PanelFieldPx("header"); hdr.y = 228f; hdr.height = 38f; hdr.x = 900f; hdr.width = 260f;      // the name sits in the bar's left part, clear of the centre peak      // P2629: the panel top ornament peaks into the lower half of the header bar: the text stays in its upper half
            PlaceInSection(body, "AvatarName", hdr, 0, 28, TextAnchor.MiddleCenter);
            Transform nameObj = Find(body, "AvatarName");
            _infoHeader = nameObj != null ? nameObj.GetComponent<Text>() : null;
            if (_infoHeader != null) { _infoHeaderBase = _infoHeader.text; _infoHeader.fontStyle = FontStyle.Bold; _infoHeader.color = gold; _infoHeader.text = InfoHeaderText(_infoHeaderBase, LookName(CurrentLook(profile))); }
            Transform lvl = Find(body, "AvatarLevel"); if (lvl != null) { Text lt = lvl.GetComponent<Text>(); lt.enabled = false; } // the level is in the bars below; the object stays (readers use it)
            string[] combat = (Find(body, "CombatStats") != null ? Find(body, "CombatStats").GetComponent<Text>().text : string.Empty).Split('\n');
            Transform cs = Find(body, "CombatStats"); if (cs != null) cs.GetComponent<Text>().enabled = false;
            Transform fc = Find(body, "AvatarFeaturedCard");
            if (fc != null) fc.GetComponent<Text>().enabled = false;

            // the four rings carry the four equipped spells: the borderless 3D spell object, fitted inside the ring (preserveAspect, no extra frame)
            List<AvatarSpell> spellCatalog = AvatarSpell.CreateCatalog();
            for (int i = 0; i < 4; i++)
            {
                string spellId = profile != null && profile.equippedSpellIds != null && i < profile.equippedSpellIds.Count ? profile.equippedSpellIds[i] : null;
                AvatarSpell spell = string.IsNullOrEmpty(spellId) ? null : spellCatalog.Find(s => s.Id == spellId);
                if (spell == null) continue;
                Rect sr = PanelFieldPx("stat_socket_" + (i + 1));
                float inset = Mathf.Min(sr.width, sr.height) * 0.14f;
                var go = new GameObject("AvatarInfoSpell_" + (i + 1), typeof(RectTransform), typeof(Image));
                go.transform.SetParent(body, false);
                Image im = go.GetComponent<Image>(); im.raycastTarget = false; im.preserveAspect = true;
                im.sprite = SpellLoadoutPickerPresenter.SpellIcon(spell); im.enabled = im.sprite != null;
                SetPx(im.rectTransform, sr.xMin + inset, sr.yMin + inset, sr.xMax - inset, sr.yMax - inset);
                _avatarSections[0].Add(go);
            }
            // the bars: level and the next bonus, then the live combat numbers (the same lines the old rows and sockets read)
            int avatarLevel = profile != null ? Mathf.Max(1, profile.avatarLevel) : 1;
            LevelProgress.Info levelInfo = LevelProgress.For(avatarLevel);
            string bar1 = levelInfo.NextBonusLevel > 0
                ? StringTable.F("avatarpresenter.info_bar_level_next", "Level {0}  ·  next bonus at {1}", avatarLevel, levelInfo.NextBonusLevel)
                : StringTable.F("avatarpresenter.info_bar_level_max", "Level {0}  ·  all bonuses earned", avatarLevel);
            string bar2 = StringTable.F("avatarpresenter.info_bar_stats", "Cap {0}  ·  Turn 1: {1}  ·  HP {2}", Number(Line(combat, 0)), Number(Line(combat, 1)), Number(Line(combat, 2)));
            // P2624: the two info bars (level / next bonus, cap / turn 1 / HP) sat under the next-reward panel and showed through as a ghost caption above the middle ring; the reward panel badges already carry the same three numbers, so the bars are not built.
            // CR-199: the NEXT LEVEL REWARD panel (Panel_NextReward_3) fills the area of the six painted stat rows (they repeat what the header, rings and bars now say)
            Rect r1 = PanelFieldPx("stat_row_1"), r6 = PanelFieldPx("stat_row_6");
            float rw = (r1.width + 56f), rh = rw * 519f / 713f, rx = r1.center.x - rw * 0.5f, ry = r6.yMax - rh + 6f;
            GameObject reward = LevelProgress.BuildNextReward(body, new Rect(rx, ry, rw, rh), avatarLevel);
            _avatarSections[0].Add(reward);
            // the three badges show the avatar's REAL values (the same ones as the bars): energy cap, starting HP and the level; each caption is two short lines inside its badge
            string[] badgeValues = { Number(Line(combat, 0)), Number(Line(combat, 2)), avatarLevel.ToString() };
            string[] badgeCaptions = { StringTable.T("avatarpresenter.info_badge_energy_cap", "RESOURCE CAP"), StringTable.T("avatarpresenter.info_badge_start_hp", "STARTING HEALTH"), StringTable.T("avatarpresenter.info_badge_level", "LEVEL") };
            for (int b = 0; b < 3; b++)
            {
                Transform vt = reward.transform.Find("Value_" + (b + 1)), lt2 = reward.transform.Find("Label_" + (b + 1));
                if (vt == null || lt2 == null) continue;
                RectTransform vr = (RectTransform)vt;
                float cx = (vr.anchorMin.x + vr.anchorMax.x) * 0.5f * 1920f, cy = (1f - (vr.anchorMin.y + vr.anchorMax.y) * 0.5f) * 1080f, d = (vr.anchorMax.x - vr.anchorMin.x) * 1920f / 1.1f;
                Text valueText = vt.GetComponent<Text>(); valueText.text = badgeValues[b]; valueText.resizeTextMinSize = 14;
                Text cap = lt2.GetComponent<Text>(); cap.text = badgeCaptions[b].Replace("\\n", "\n");      // P2506: a table that stores the line break as the two characters backslash-n (en.json did: the labels read RESOURCENCA P and STARTING NHE ALTH) still breaks the line
                cap.resizeTextMaxSize = 24; cap.resizeTextMinSize = 21;      /* P2535: 21 px floor = 14 px at the owner window */ cap.horizontalOverflow = HorizontalWrapMode.Wrap; cap.verticalOverflow = VerticalWrapMode.Truncate; cap.lineSpacing = 0.9f;
                LevelProgress.Px((RectTransform)lt2, new Rect(cx - 100f, cy + d * 0.5f + 26f, 200f, 34f)); cap.horizontalOverflow = HorizontalWrapMode.Overflow; cap.resizeTextMaxSize = 22; cap.resizeTextMinSize = 18;
                string[] badgeExplain = { StringTable.T("avatarpresenter.info_explain_cap", "Max Resource held"), StringTable.T("avatarpresenter.info_explain_hp", "HP at battle start"), StringTable.T("avatarpresenter.info_explain_level", "Your Avatar level") };
                Text ex = LevelProgress.Label(reward.transform, "BadgeExplain_" + (b + 1), badgeExplain[b], new Rect(cx - 108f, cy + d * 0.5f + 58f, 216f, 30f), 18, new Color(0.86f, 0.82f, 0.70f), TextAnchor.UpperCenter, 18); ex.resizeTextForBestFit = false; ex.fontSize = 18; ex.horizontalOverflow = HorizontalWrapMode.Wrap; ex.verticalOverflow = VerticalWrapMode.Overflow;      // P2667: one line of meaning under each number      // P2535: clear of the ring (14 px gap), two lines at 21 px      // under the ring, inside the badge tray, two lines at most (P2506: 120 x 44, room for RESOURCE / CAP and STARTING / HEALTH on two lines)
            }
            // the empty header bar of the reward panel carries the section title
            Text rewardTitle = LevelProgress.Label(reward.transform, "RewardTitle", levelInfo.NextBonusLevel > 0 ? StringTable.T("avatarpresenter.info_next_reward", "NEXT LEVEL REWARD") : StringTable.T("avatarpresenter.info_bonuses_earned", "LEVEL BONUSES"),
                new Rect(rx + rw * 0.17f, ry + rh * 0.925f, rw * 0.66f, rh * 0.07f), 22, gold, TextAnchor.MiddleCenter, 20);      // P2535: the title stands in the reward panel BOTTOM bar (it was in the top bar, on top of the avatar header)

            // ---- SPELLS (section 1): the heading, six sockets in two rows of three, the MANAGE pill (the existing Spell Loadout entry)
            Rect body0 = Avatar3DLayout.SectionInner;      // AVFIX: the free area inside the section frame (872 x 532)
            PlaceInSection(body, "SpellRowLabel", Rect.MinMaxRect(body0.xMin, body0.yMin, body0.xMax, body0.yMin + 36f), 1, 24, TextAnchor.MiddleCenter);
            // P2616: the equipped spells as rows: the 3D spell object, the NAME, the energy COST and cooldown, and a one-line EFFECT (the same filled description the loadout shows)
            const float rowH = 116f, rowGap = 8f, iconW = 92f;
            for (int i = 0; i < SpellLoadoutAutoEquip.MaxSlotCount; i++)
            {
                float y = body0.yMin + 40f + i * (rowH + rowGap);
                string spellId = profile != null && profile.equippedSpellIds != null && i < profile.equippedSpellIds.Count ? profile.equippedSpellIds[i] : null;
                AvatarSpell sp = string.IsNullOrEmpty(spellId) ? null : spellCatalog.Find(q => q.Id == spellId);
                Image plate = Img3D(decor, "SpellRow3D_" + i, null, new Rect(body0.xMin, y, body0.width, rowH));
                plate.enabled = true; plate.preserveAspect = false; plate.color = new Color(0.04f, 0.055f, 0.05f, 0.9f);
                var edge = plate.gameObject.AddComponent<Outline>(); edge.effectColor = new Color(0.86f, 0.72f, 0.38f, 0.45f); edge.effectDistance = new Vector2(2f, -2f);
                _avatarSections[1].Add(plate.gameObject);
                PlaceInSection(body, "SpellSlot_" + i, Rect.MinMaxRect(body0.xMin + 12f, y + 12f, body0.xMin + 12f + iconW, y + 12f + iconW), 1, 22, TextAnchor.MiddleCenter);
                float tx = body0.xMin + 12f + iconW + 14f, tw = body0.xMax - 12f - tx;
                string nameText = sp != null ? sp.Name : StringTable.T("avatarpresenter_kit3d.spell_empty", "Empty slot");
                string costText = sp != null ? StringTable.F("avatarpresenter_kit3d.spell_cost", "Cost {0} Energy  ·  Cooldown {1}", sp.EnergyCost, sp.CooldownTicks) : StringTable.T("avatarpresenter_kit3d.spell_empty_hint", "Pick a spell with MANAGE");
                string effectText = sp != null ? sp.Description : string.Empty;
                NewSectionText(body, "SpellName_" + i, nameText, Rect.MinMaxRect(tx, y + 4f, tx + tw, y + 36f), 1, 26, TextAnchor.MiddleLeft, gold, true);
                NewSectionText(body, "SpellCost_" + i, costText, Rect.MinMaxRect(tx, y + 40f, tx + tw, y + 66f), 1, 22, TextAnchor.MiddleLeft, new Color(0.45f, 0.9f, 0.8f));
                if (sp != null) NewSectionText(body, "SpellEffect_" + i, effectText, Rect.MinMaxRect(tx, y + 66f, tx + tw, y + rowH - 4f), 1, 20, TextAnchor.UpperLeft, ivory);
            }
            Transform manage = Find(body, "Btn_SpellLoadout");
            if (manage != null)
            {
                Image mi = manage.GetComponent<Image>(); mi.sprite = Piece3D("Pill_Manage"); mi.type = Image.Type.Simple; mi.preserveAspect = true; mi.color = Color.white;
                Rect mp = Avatar3DLayout.ManagePill;
                SetPx((RectTransform)manage, mp.xMin, mp.yMin, mp.xMax, mp.yMax);      // CR-155: persistent under the panel (BuildAvatarChrome re-parents it)
                Transform label = manage.Find("Label");
                if (label != null)
                {
                    Text lt = label.GetComponent<Text>(); lt.fontSize = 22; FitText(lt, 22);
                    PlateField f = PlateTextField.Load("Pill_Manage", "label", Avatar3DLayout.Fields);
                    var rt = (RectTransform)label; rt.anchorMin = new Vector2(f.x0, 1f - f.y1); rt.anchorMax = new Vector2(f.x1, 1f - f.y0); rt.offsetMin = rt.offsetMax = Vector2.zero;
                }
            }

            // ---- DECK (section 2): the heading and the deck slots, five per row
            PlaceInSection(body, "DeckStripLabel", Rect.MinMaxRect(body0.xMin, body0.yMin, body0.xMax, body0.yMin + 36f), 2, 24, TextAnchor.MiddleCenter);
            int deckSlots = 0;
            while (Find(body, "DeckSlot_" + deckSlots) != null) deckSlots++;
            // QA 2026-11-08 (owner image 73): the cards were tiny with a big empty panel below. The grid now takes the largest card that fits the section body (width and height), centred; the deck name and the EDIT DECK button stand at the bottom of the panel.
            const float dgap = 12f, footerH = 96f;
            Rect grid = Rect.MinMaxRect(body0.xMin, body0.yMin + 52f, body0.xMax, body0.yMax - footerH);
            DeckGridLayout.Result dl = DeckGridLayout.Compute(deckSlots, grid.width, grid.height, dgap, 1.5f, 10);
            float gridW = dl.Columns * dl.CardW + (dl.Columns - 1) * dgap, gridH = dl.Rows * dl.CardH + (dl.Rows - 1) * dgap;
            float dx0 = grid.xMin + (grid.width - gridW) * 0.5f, dy0 = grid.yMin + Mathf.Max(0f, (grid.height - gridH) * 0.5f);
            for (int i = 0; i < deckSlots; i++)
            {
                float x = dx0 + (i % dl.Columns) * (dl.CardW + dgap), y = dy0 + (i / dl.Columns) * (dl.CardH + dgap);
                Transform slot = Find(body, "DeckSlot_" + i);
                SetPx((RectTransform)slot, x, y, x + dl.CardW, y + dl.CardH);
                if (slot.childCount == 0)
                {
                    Image empty = Img3D(slot, "EmptySlot", Piece3D("CardSlot_Empty"), Rect.MinMaxRect(0f, 0f, 1f, 1f));      // an unfilled deck slot shows the kit's empty card slot, not a hole
                    UISharedFoundation.StretchFull(empty.rectTransform); empty.preserveAspect = false;
                }
                _avatarSections[2].Add(slot.gameObject);
            }
            BuildDeckFooter(body, body0, footerH);

            // ---- BONUSES (section 3): two columns over the full inner width: squad synergy on the left, lane boosts on the right
            float by = body0.yMin, colGap = 28f, colW = (body0.width - colGap) * 0.5f;
            float lx0 = body0.xMin, lx1 = lx0 + colW, rx0 = lx1 + colGap, rx1 = body0.xMax;
            PlaceInSection(body, "SynergyTitle", Rect.MinMaxRect(lx0, by, lx1, by + 36f), 3, 26, TextAnchor.MiddleLeft);
            PlaceInSection(body, "SynergySubTitle", Rect.MinMaxRect(lx0, by + 38f, lx1, by + 70f), 3, 22, TextAnchor.MiddleLeft);
            PlaceInSection(body, SynergyLinesName, Rect.MinMaxRect(lx0, by + 76f, lx1, body0.yMax), 3, 22, TextAnchor.UpperLeft);
            PlaceInSection(body, "LaneBoostTitle", Rect.MinMaxRect(rx0, by, rx1, by + 36f), 3, 26, TextAnchor.MiddleLeft);
            PlaceInSection(body, LaneBoostLinesName, Rect.MinMaxRect(rx0, by + 40f, rx1, body0.yMax), 3, 22, TextAnchor.UpperLeft);
        }

        // ---- CR-155: the pieces of the approved Avatar mock that were missing: story pill, close X, active-avatar emblem, name plate, persistent MANAGE pill
        private GameObject _storyPanel;
        /// <summary>P2673: EditMode never draws the Story overlay (PlaySequence only records it); a test sets this to build the real overlay so the STORY tap can be seen drawing.</summary>
        public static System.Action<MyriadOfDragons.Story.StorySequence> StoryPlayerOverrideForTests;
        public const string StoryPillName = "AvatarStoryPill", CloseName = "AvatarCloseX", EmblemName = "AvatarActiveEmblem", NamePlateName = "AvatarNamePlate";
        public bool StoryPillInteractableForTests { get { Transform t = Find(_canvasObj.transform, StoryPillName); Button b = t != null ? t.GetComponent<Button>() : null; return b != null && b.interactable; } }

        private void BuildAvatarChrome(Transform decor, Transform body)
        {
            Font font = HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : MyriadOfDragons.UI.BodyFont.Regular();
            Color ivory = new Color(0.95f, 0.9f, 0.79f);

            // the name plate under the figure (behind the name text, which the figure layer adds later, above the decor)
            Img3D(decor, NamePlateName, Piece3D("Plate_Wide_1"), Avatar3DLayout.NamePlate).preserveAspect = false;

            // the active-avatar emblem and its label, above the card strip
            Img3D(decor, EmblemName, Piece3D("Emblem_ActiveAvatar"), Avatar3DLayout.Emblem);
            Text el = UISharedFoundation.CreateText(decor, "AvatarActiveLabel", StringTable.T("avatarpresenter_kit3d.active_avatar", "ACTIVE AVATAR"), UITextRole.Body, TextAnchor.MiddleCenter, new Color(0.45f, 0.9f, 0.8f), true, new Vector2(160f, 25f));
            el.font = font; el.fontSize = 18; el.fontStyle = FontStyle.Bold; el.raycastTarget = false; el.horizontalOverflow = HorizontalWrapMode.Overflow;
            SetPx(el.rectTransform, Avatar3DLayout.EmblemLabel.xMin, Avatar3DLayout.EmblemLabel.yMin, Avatar3DLayout.EmblemLabel.xMax, Avatar3DLayout.EmblemLabel.yMax);

            // the close X: the same exit as the Back arrow
            Image close = Img3D(decor, CloseName, Piece3D("Button_Close"), Avatar3DLayout.CloseButton, true);
            Button cb = close.gameObject.AddComponent<Button>(); cb.targetGraphic = close; cb.transition = Selectable.Transition.None;
            cb.onClick.AddListener(() => NavigateAway(_onBackToHome));

            // the STORY pill: a real route only when the host wires one (onOpenStory); the Avatar has no story text of its own (AvatarStoryCopy.Summary is empty by CR-89), so without a route the pill is shown dimmed and inert
            Image story = Img3D(decor, StoryPillName, Piece3D("Pill_Story"), Avatar3DLayout.StoryPill, true);
            story.preserveAspect = true;
            Button sb = story.gameObject.AddComponent<Button>(); sb.targetGraphic = story; sb.transition = Selectable.Transition.None;
            const string AvatarStorySequenceId = "intro_prologue";
            bool hasStory = _onOpenStory != null || MyriadOfDragons.Story.StoryDatabase.GetSequence(AvatarStorySequenceId) != null;      // P2667: without a host route the pill replays the opening Story overlay
            sb.interactable = hasStory; story.color = hasStory ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            if (hasStory) sb.onClick.AddListener(() =>
            {
                if (_onOpenStory != null) { NavigateAway(_onOpenStory); return; }
                MyriadOfDragons.Story.StorySequence seq = MyriadOfDragons.Story.StoryDatabase.GetSequence(AvatarStorySequenceId);
                if (seq == null) return;
                if (StoryPlayerOverrideForTests != null) StoryPlayerOverrideForTests(seq); else MyriadOfDragons.Story.StoryOverlayPresenter.PlaySequence(seq, () => { });
            });
            Text st = UISharedFoundation.CreateText(story.transform, "Label", StringTable.T("avatarpresenter_kit3d.story", "STORY"), UITextRole.Body, TextAnchor.MiddleCenter, ivory, true, new Vector2(200f, 40f));
            st.font = font; st.fontSize = 24; st.fontStyle = FontStyle.Bold; st.raycastTarget = false; FitText(st, 24, false);
            PlateField pf = PlateTextField.Load("Pill_Story", "label", Avatar3DLayout.Fields);
            var prt = st.rectTransform; prt.anchorMin = new Vector2(pf.x0, 1f - pf.y1); prt.anchorMax = new Vector2(pf.x1, 1f - pf.y0); prt.offsetMin = prt.offsetMax = Vector2.zero;

            // the MANAGE pill (the existing Spell Loadout entry) stays under the panel on every tab
            Transform manage = Find(body, "Btn_SpellLoadout");
            if (manage != null)
            {
                manage.SetParent(decor, false);
                Rect m = Avatar3DLayout.ManagePill;
                SetPx((RectTransform)manage, m.xMin, m.yMin, m.xMax, m.yMax);
                manage.SetAsLastSibling();
                Transform ml = manage.Find("Label"); Text mt = ml != null ? ml.GetComponent<Text>() : null;
                if (mt != null) { mt.fontSize = 20; mt.horizontalOverflow = HorizontalWrapMode.Wrap; mt.resizeTextForBestFit = true; mt.resizeTextMinSize = 18; mt.resizeTextMaxSize = 20; }
            }
        }

        /// <summary>The avatar's look name (the title line under the player name): The Lady, or the chosen card's name.</summary>
        private static string LookName(AvatarAppearance.Look look)
        {
            if (look == null) return string.Empty;
            CardDatabase db = CardDatabase.Instance;
            Card c = look.Kind == AvatarAppearance.Kind.Card && db != null ? db.GetCard(look.Id) : null;
            return look.Kind == AvatarAppearance.Kind.Lady ? StringTable.T("avatarpresenter_kit3d.the_lady", "The Lady") : c != null ? c.DisplayName : look.Id;
        }

        private static string InfoHeaderText(string playerName, string lookName)
        {
            if (string.IsNullOrEmpty(lookName)) return playerName;
            bool defaultName = string.IsNullOrWhiteSpace(playerName) || string.Equals(playerName, StringTable.T("avatarpresenter.your_avatar", "YOUR AVATAR"), StringComparison.Ordinal);
            return defaultName ? lookName.ToUpperInvariant() : playerName + "  ·  " + lookName;      // P2633: the default name shows only the avatar's own name (the long prefix reached the ornament peak)
        }

        private static string Line(string[] lines, int i) => i >= 0 && i < lines.Length ? lines[i].Trim() : string.Empty;
        private static string Number(string line)
        {
            var m = System.Text.RegularExpressions.Regex.Match(line ?? string.Empty, @"(\d+)");
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        private void BuildAvatarTabs(Transform decor)
        {
            _avatarTabImages.Clear();
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Sprite normal = Piece3D("TabSocket_" + (i + 1) + "_Normal");
                float w = normal != null ? normal.rect.width * Avatar3DLayout.TabScale : 143f, h = normal != null ? normal.rect.height * Avatar3DLayout.TabScale : 105f;
                Rect r = new Rect(Avatar3DLayout.TabColumn.xMin, Avatar3DLayout.TabColumn.yMin + i * Avatar3DLayout.TabPitch, w, h);
                Image tab = Img3D(decor, "AvatarTab_" + AvatarTabNames[i], normal, r, true);
                tab.preserveAspect = true;
                Button b = tab.gameObject.AddComponent<Button>(); b.targetGraphic = tab; b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => ShowAvatarTab(idx));
                Font font = HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : MyriadOfDragons.UI.BodyFont.Regular();
                var lg = new GameObject("Label", typeof(RectTransform), typeof(Text));
                lg.transform.SetParent(tab.transform, false);
                Text lt = lg.GetComponent<Text>(); lt.font = font; lt.text = AvatarTabNames[i]; lt.fontSize = 22; lt.fontStyle = FontStyle.Bold; lt.alignment = TextAnchor.MiddleCenter;
                lt.color = new Color(0.95f, 0.9f, 0.79f); lt.raycastTarget = false; FitText(lt, 22);
                PlateField f = PlateTextField.Load("TabSocket_" + (i + 1) + "_Normal", "label", Avatar3DLayout.Fields);
                var rt = (RectTransform)lg.transform; rt.anchorMin = new Vector2(f.x0, 1f - f.y1); rt.anchorMax = new Vector2(f.x1, 1f - f.y0); rt.offsetMin = rt.offsetMax = Vector2.zero;
                _avatarTabImages.Add(new KeyValuePair<Image, int>(tab, i));
            }
        }

        /// <summary>Shows one section of the Overview panel and lights its tab. Visual only: no data, rule or route changes.</summary>
        public void ShowAvatarTab(int tab)
        {
            _avatarTab = Mathf.Clamp(tab, 0, 3);
            for (int s = 0; s < _avatarSections.Length; s++)
                foreach (GameObject g in _avatarSections[s]) if (g != null) g.SetActive(s == _avatarTab);
            if (_overviewCover != null) _overviewCover.gameObject.SetActive(_avatarTab != 0);      // INFO shows the painted panel as is; the other tabs sit in their own frame
            if (_overviewPanelImage != null) _overviewPanelImage.gameObject.SetActive(_avatarTab == 0);
            foreach (var kv in _avatarTabImages)
            {
                Sprite sp = Piece3D("TabSocket_" + (kv.Value + 1) + (kv.Value == _avatarTab ? "_Selected" : "_Normal"));
                if (sp != null) kv.Key.sprite = sp;
            }
        }

        private void BuildFigureAndStrip(PlayerProfile profile)
        {
            Transform canvas = _canvasObj.transform;
            var layer = new GameObject(Avatar3DLayout.Root, typeof(RectTransform));
            layer.transform.SetParent(canvas, false);
            UISharedFoundation.StretchFull((RectTransform)layer.transform);

            // the figure: bottom-centre on the dais
            _figureImage = Img3D(layer.transform, Avatar3DLayout.FigureName, null, Avatar3DLayout.FigureBox);
            AvatarAppearance.Look look = CurrentLook(profile);
            FigureMotionRig.Attach(_figureImage, look != null && look.Kind == AvatarAppearance.Kind.Card ? look.Id : "avatar_hero");
            Font font = HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : MyriadOfDragons.UI.BodyFont.Regular();
            _nameLine = MakeLine(layer.transform, "AvatarLookName", Avatar3DLayout.NameLine, font, 26, new Color(0.9f, 0.76f, 0.42f), true);
            Text cosmetic = MakeLine(layer.transform, Avatar3DLayout.CosmeticName, Avatar3DLayout.CosmeticLine, font, 22, new Color(0.92f, 0.88f, 0.78f), false);
            cosmetic.text = AvatarAppearance.CosmeticLine;
            // CR-754 (P754): the note is 1035 px wide at 20 px and the free span is 705 (the strip and the notice line are its neighbours): it wraps to two lines, best-fit 18..20, held at 18 against the skin's 22 px lift
            cosmetic.resizeTextForBestFit = true; cosmetic.resizeTextMinSize = 18; cosmetic.resizeTextMaxSize = 20; cosmetic.fontSize = 20; cosmetic.lineSpacing = 0.9f; cosmetic.horizontalOverflow = HorizontalWrapMode.Wrap; cosmetic.verticalOverflow = VerticalWrapMode.Truncate;
            if (cosmetic.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) cosmetic.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 18;      // CR-530: one line in its 30 px band (it measured 54 px as two wrapped lines)
            _noticeLine = MakeLine(layer.transform, Avatar3DLayout.NoticeName, Avatar3DLayout.NoticeLine, font, 22, new Color(1f, 0.78f, 0.5f), false);

            // the strip of collected cards
            var vp = new GameObject(Avatar3DLayout.StripName, typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(ScrollRect));
            vp.transform.SetParent(layer.transform, false);
            SetPx((RectTransform)vp.transform, Avatar3DLayout.Strip.xMin, Avatar3DLayout.Strip.yMin, Avatar3DLayout.Strip.xMax, Avatar3DLayout.Strip.yMax);
            vp.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(vp.transform, false);
            var cr = (RectTransform)content.transform;
            cr.anchorMin = new Vector2(0f, 1f); cr.anchorMax = new Vector2(1f, 1f); cr.pivot = new Vector2(0.5f, 1f);
            ScrollRect sr = vp.GetComponent<ScrollRect>();
            sr.viewport = (RectTransform)vp.transform; sr.content = cr; sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f;

            List<AvatarAppearance.StripSlot> slots = AvatarAppearance.BuildStrip(AvatarAppearance.OwnedCardIds(profile), look, FigureExists);
            cr.sizeDelta = new Vector2(0f, slots.Count * Avatar3DLayout.StripPitch);
            CardDatabase db = CardDatabase.Instance;
            _stripFrames.Clear();
            for (int i = 0; i < slots.Count; i++) BuildStripSlot(cr, slots[i], i, db, font);
            ApplyLook(look);
        }

        private static Text MakeLine(Transform parent, string name, Rect r, Font font, int size, Color color, bool bold)
        {
            Text t = UISharedFoundation.CreateText(parent, name, string.Empty, UITextRole.Body, TextAnchor.MiddleCenter, color, true, new Vector2(r.width, r.height));
            t.font = font; t.fontSize = size; t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size;
            UISharedFoundation.ApplyTextShadow(t);
            SetPx(t.rectTransform, r.xMin, r.yMin, r.xMax, r.yMax);
            return t;
        }

        private AvatarAppearance.Look CurrentLook(PlayerProfile profile)
        {
            CardDatabase db = CardDatabase.Instance;
            Card featured = FeaturedCardFor(profile, db);
            return AvatarAppearance.Resolve(AvatarAppearanceStore.Get(profile), featured != null ? featured.Id : null, AvatarAppearance.OwnedCardIds(profile), FigureExists);
        }

        public AvatarAppearance.Look LookForTests => CurrentLook(SaveManager.SaveData);
        public Sprite FigureSpriteForTests => _figureImage != null ? _figureImage.sprite : null;
        public string NoticeTextForTests => _noticeLine != null ? _noticeLine.text : null;

        private void BuildStripSlot(RectTransform content, AvatarAppearance.StripSlot slot, int index, CardDatabase db, Font font)
        {
            var go = new GameObject("StripSlot_" + slot.Id, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(content, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(Avatar3DLayout.StripSlotW, Avatar3DLayout.StripSlotH);
            rt.anchoredPosition = new Vector2(0f, -index * Avatar3DLayout.StripPitch);
            Image frame = go.GetComponent<Image>();
            frame.sprite = Piece3D(slot.Locked ? "CardSlot_Locked" : slot.Selected ? "CardSlot_Selected" : "CardSlot_Empty"); frame.preserveAspect = false; frame.color = Color.white;
            Button b = go.GetComponent<Button>(); b.targetGraphic = frame; b.transition = Selectable.Transition.None; b.interactable = !slot.Locked;
            string id = slot.Id;
            b.onClick.AddListener(() => OnStripSlot(id));
            _stripFrames.Add(new KeyValuePair<AvatarAppearance.StripSlot, Image>(slot, frame));

            Sprite thumb = slot.IsLady ? LadyFigureSprite() : slot.Locked ? null : EmpireSpriteLoader.Load(AvatarAppearance.FigureResource(slot.Id));
            if (thumb != null)
            {
                Image t = Img3D(go.transform, "Thumb", thumb, Rect.MinMaxRect(0f, 0f, 1f, 1f));
                var tr = t.rectTransform; tr.anchorMin = new Vector2(0.15f, 0.38f); tr.anchorMax = new Vector2(0.85f, 0.88f); tr.offsetMin = tr.offsetMax = Vector2.zero;      // inside the frame interior (0.11-0.90 x 0.11-0.82), above the name
            }
            string label = slot.IsLady ? "Lady" : slot.Locked ? AvatarAppearance.FigureComingLine : (db != null && db.GetCard(slot.Id) != null ? db.GetCard(slot.Id).DisplayName : slot.Id);
            Text lt = UISharedFoundation.CreateText(go.transform, "Label", label, UITextRole.Body, TextAnchor.MiddleCenter, slot.Locked ? new Color(0.7f, 0.68f, 0.62f) : new Color(0.96f, 0.92f, 0.8f), true, new Vector2(Avatar3DLayout.StripSlotW - 20f, 44f));
            lt.font = font; lt.fontSize = 20; lt.raycastTarget = false; lt.fontStyle = FontStyle.Bold;
            lt.horizontalOverflow = HorizontalWrapMode.Wrap; lt.verticalOverflow = VerticalWrapMode.Truncate; lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 18; lt.resizeTextMaxSize = 20;
            var lr = lt.rectTransform; lr.anchorMin = new Vector2(0.15f, 0.185f); lr.anchorMax = new Vector2(0.85f, 0.37f); lr.offsetMin = lr.offsetMax = Vector2.zero;      // the name sits inside the frame, above its foot ornament, two lines of 18 px
        }

        /// <summary>A tap on a strip slot sets the Avatar's look (cosmetic only) through <see cref="AvatarAppearanceStore"/>; a locked slot (no 3D figure yet) does nothing.</summary>
        public void SelectForTests(string id) => OnStripSlot(id);

        private void OnStripSlot(string id)
        {
            PlayerProfile profile = SaveManager.SaveData;
            if (profile == null) return;
            bool lady = string.Equals(id, AvatarAppearance.LadyId, StringComparison.Ordinal);
            if (!lady && !AvatarAppearance.Selectable(id, AvatarAppearance.OwnedCardIds(profile), FigureExists)) return;
            AvatarAppearanceStore.Set(profile, id);
            SaveManager.Save();
            ApplyLook(CurrentLook(profile));
        }

        private void ApplyLook(AvatarAppearance.Look look)
        {
            if (_figureImage != null)
            {
                Sprite s = SpriteForLook(look);
                _figureImage.sprite = s; _figureImage.enabled = s != null;
                if (s != null)
                {
                    // fit the height first, bottom edge on the dais, centred on the box
                    Rect box = Avatar3DLayout.FigureBox;
                    float aspect = s.rect.width / Mathf.Max(1f, s.rect.height);
                    float h = Mathf.Min(box.height, box.width / aspect), w = h * aspect;
                    float cx = (box.xMin + box.xMax) * 0.5f;
                    SetPx(_figureImage.rectTransform, cx - w * 0.5f, box.yMax - h, cx + w * 0.5f, box.yMax);
                }
                if (_figureImage.GetComponent<FigureBottomFade>() == null) _figureImage.gameObject.AddComponent<FigureBottomFade>();      // AVFIX: the source art ends in a hard edge: fade its lowest 140 px into the scene (after FigureMotionRig, which Attach added first)
                AvatarHeroStage hero = _figureImage.GetComponent<AvatarHeroStage>() ?? _figureImage.gameObject.AddComponent<AvatarHeroStage>();      // CR-490: the Lady (or the chosen card) in 3D over the 2D image; the 2D image stays when no model can be shown
                hero.Fallback2D = _figureImage;
                if (MyriadOfDragons.Metagame.ReleaseFlags.Avatar3dHeroEnabled) hero.ShowLook(look);      // P2506: the painted 2D figure is the hero; the 3D path stays behind release flag avatar_3d_hero (default false)
                else { hero.Clear(); _figureImage.enabled = _figureImage.sprite != null; }
                if (hero.Raw != null)
                {
                    // the render image is a SQUARE (the render texture is 1024 x 1024), bottom-centred in the figure box: nothing is stretched
                    Rect fb = Avatar3DLayout.FigureBox; float side = Mathf.Min(fb.width, fb.height), cx = (fb.xMin + fb.xMax) * 0.5f;
                    SetPx(hero.Raw.rectTransform, cx - side * 0.5f, fb.yMax - side, cx + side * 0.5f, fb.yMax);
                }
            }
            if (_nameLine != null) _nameLine.text = LookName(look);
            if (_infoHeader != null) _infoHeader.text = InfoHeaderText(_infoHeaderBase, LookName(look));      // the INFO header follows the chosen avatar
            if (_noticeLine != null) _noticeLine.text = look.Notice ?? string.Empty;
            foreach (var kv in _stripFrames)
            {
                bool selected = kv.Key.IsLady ? look.Kind == AvatarAppearance.Kind.Lady : look.Kind == AvatarAppearance.Kind.Card && look.Id == kv.Key.Id;
                if (kv.Key.Locked) continue;
                Sprite piece = Piece3D(selected ? "CardSlot_Selected" : "CardSlot_Empty");
                if (piece != null) kv.Value.sprite = piece;
            }
        }
    }
    /// <summary>The largest card (2:3 by default) grid that fits a box: tries 2..5 columns and keeps the widest card whose rows also fit the height. Plain logic, testable.</summary>
    public static class DeckGridLayout
    {
        public struct Result { public int Columns, Rows; public float CardW, CardH; }

        public static Result Compute(int count, float width, float height, float gap, float aspectHOverW, int maxColumns = 5)
        {
            var best = new Result { Columns = 1, Rows = Mathf.Max(1, count), CardW = 1f, CardH = aspectHOverW };
            if (count <= 0) { best.Rows = 0; return best; }
            for (int cols = 2; cols <= Mathf.Max(2, maxColumns); cols++)
            {
                int rows = (count + cols - 1) / cols;
                float wByWidth = (width - (cols - 1) * gap) / cols;
                float hAvail = (height - (rows - 1) * gap) / rows;
                float w = Mathf.Min(wByWidth, hAvail / aspectHOverW);
                if (w > best.CardW || best.CardW <= 1f) best = new Result { Columns = cols, Rows = rows, CardW = w, CardH = w * aspectHOverW };
            }
            return best;
        }
    }

    /// <summary>AVFIX: fades the bottom of an Image to transparent by scaling each vertex alpha with its height above the rect bottom. Runs after FigureMotionRig (component order), so it works on the rig's 8 x 8 grid; a plain 6-vertex quad is split in two so the ramp is still local.</summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class FigureBottomFade : BaseMeshEffect
    {
        public float FadePx = 140f;
        private readonly List<UIVertex> _v = new List<UIVertex>(128);

        public static float AlphaAt(float heightAboveBottom, float fadePx) => fadePx <= 0f ? 1f : Mathf.Clamp01(heightAboveBottom / fadePx);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || graphic == null || vh.currentVertCount == 0) return;
            Rect rect = graphic.rectTransform.rect;
            vh.GetUIVertexStream(_v);
            if (_v.Count == 6)
            {   // a plain quad: split at the fade line so the ramp does not run over the whole height
                float minY = float.MaxValue, maxY = float.MinValue, minX = float.MaxValue, maxX = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue, uMin = float.MaxValue, uMax = float.MinValue;
                foreach (UIVertex q in _v) { minY = Mathf.Min(minY, q.position.y); maxY = Mathf.Max(maxY, q.position.y); minX = Mathf.Min(minX, q.position.x); maxX = Mathf.Max(maxX, q.position.x); vMin = Mathf.Min(vMin, q.uv0.y); vMax = Mathf.Max(vMax, q.uv0.y); uMin = Mathf.Min(uMin, q.uv0.x); uMax = Mathf.Max(uMax, q.uv0.x); }
                float h = Mathf.Max(1f, maxY - minY), fade = Mathf.Min(FadePx, h * 0.9f), midY = minY + fade, t = fade / h, vMid = Mathf.Lerp(vMin, vMax, t);
                Color32 c = _v[0].color; Color32 c0 = new Color32(c.r, c.g, c.b, 0);
                vh.Clear();
                AddRow(vh, minX, maxX, minY, midY, uMin, uMax, vMin, vMid, c0, c);
                AddRow(vh, minX, maxX, midY, maxY, uMin, uMax, vMid, vMax, c, c);
                return;
            }
            for (int i = 0; i < _v.Count; i++)
            {
                UIVertex v = _v[i];
                float a = AlphaAt(v.position.y - rect.yMin, FadePx);
                v.color = new Color32(v.color.r, v.color.g, v.color.b, (byte)Mathf.RoundToInt(v.color.a * a));
                _v[i] = v;
            }
            vh.Clear(); vh.AddUIVertexTriangleStream(_v);
        }

        private static void AddRow(VertexHelper vh, float x0, float x1, float y0, float y1, float u0, float u1, float v0, float v1, Color32 cBottom, Color32 cTop)
        {
            int n = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, y0), cBottom, new Vector4(u0, v0)); vh.AddVert(new Vector3(x0, y1), cTop, new Vector4(u0, v1));
            vh.AddVert(new Vector3(x1, y1), cTop, new Vector4(u1, v1)); vh.AddVert(new Vector3(x1, y0), cBottom, new Vector4(u1, v0));
            vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n + 2, n + 3, n);
        }
    }
}
