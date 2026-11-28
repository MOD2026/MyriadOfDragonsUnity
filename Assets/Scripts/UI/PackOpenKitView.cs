using System.Collections.Generic;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-34: binds the approved Pack Open kit (KIT_PACK_OPEN_V1, imported unchanged under Resources/UI/PackOpenKit) to the RESULT stage of
    /// <see cref="PackOpenOverlayPresenter"/>. The shop stays dimmed behind (a dark scrim, no backdrop image); the framed panel carries the dragon crest and the two side
    /// dragons; the first card sits in the HIGH PULL frame (blue glow, tag, ATK / HP plates) and the others are dragon card backs that flip to the real card face
    /// (CardFaceKitV2 rarity frames) one by one as the existing reveal runner reveals them. Nothing here touches the reveal timings, Skip, Reduced Motion, the pack data
    /// or any grant: the existing tiles stay the runner's tiles; this only restyles them and adds the decoration around them.</summary>
    public sealed class PackOpenKitView : MonoBehaviour
    {
        public const string Root = "UI/PackOpenKit/";
        private static Sprite S(string n) => n != null && n.StartsWith("C3:") ? Resources.Load<Sprite>("UI/Cards3DV1/pieces/" + n.Substring(3)) : Resources.Load<Sprite>(Root + n);      // CR-211 (8): "C3:" = a Cards3DV1 piece
        public static bool Available => S("PO_Panel_FrameRing") != null && S("PO_CardBack_Dragon_Full") != null;

        private sealed class BackSlot { public RectTransform Rect; public CanvasGroup Group; public CanvasGroup TileGroup; public RectTransform TileRect; }
        private sealed class KitButton { public Button Button; public Image Plate; public GameObject LockIcon, LockPatch; }

        private readonly List<BackSlot> _backs = new List<BackSlot>();
        private readonly List<KitButton> _buttons = new List<KitButton>();
        private PackOpenRevealRunner _runner;
        private Text _progress, _counterNum, _counterRight, _hint;

        private static readonly Color DisabledTint = new Color(0.58f, 0.60f, 0.66f, 1f);

        // ---- canvas px (1920x1080, top-left): reference (1672x941) x 1.148
        private static readonly Rect HighPullRect = new Rect(704f, 144f, 512f, 768f);
        private static readonly Rect PrimaryRect = new Rect(224f, 888f, 656f, 102f);
        /// <summary>The approved kit places Skip clear of the Continue plate at the panel's top-right (canvas space, 1920x1080); the geometry's CloseBack slot is only the pre-kit default.</summary>
        public static readonly Rect SkipSlot = new Rect(1540f, 96f, 250f, 64f);
        public static Rect PrimarySlot(bool hasSecondButton) => hasSecondButton ? PrimaryRect : new Rect(632f, 888f, 656f, 102f);
        private static readonly Rect SecondaryRect = new Rect(1068f, 888f, 660f, 102f);

        public static void Bind(GameObject overlayRoot, RectTransform panel, PackReceiptResult result, CardDatabase db, PackOpenRevealRunner runner,
            Text title, Text subtitle, Text progress, Button continueBtn, Button openCollectionBtn, Button skipBtn, Button drawAgainBtn = null, string drawAgainReason = null)
        {
            if (!Available || overlayRoot == null || panel == null || result == null) return;
            panel.anchorMin = Vector2.zero; panel.anchorMax = Vector2.one; panel.offsetMin = panel.offsetMax = Vector2.zero; panel.sizeDelta = Vector2.zero; // full-screen host for canvas-px placement
            PackOpenKitView view = overlayRoot.AddComponent<PackOpenKitView>();
            view._runner = runner;
            view._progress = progress;
            view.Build(panel, result, db, title, subtitle, progress, continueBtn, openCollectionBtn, skipBtn, drawAgainBtn, drawAgainReason);
        }

        private static Image Add(Transform parent, string name, string sprite, Rect px, bool first = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            if (first) go.transform.SetAsFirstSibling();
            DeckShellKit.Place((RectTransform)go.transform, new Vector4(px.x, px.y, px.width, px.height));
            Image img = go.GetComponent<Image>();
            Sprite sp = S(sprite);
            img.sprite = sp; img.preserveAspect = false;
            img.color = sp != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;
            return img;
        }

        private static Text Label(Transform parent, string name, string text, Rect px, int size, TextAnchor anchor, bool bold, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            DeckShellKit.Place((RectTransform)go.transform, new Vector4(px.x, px.y, px.width, px.height));
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : HomeArtBoundLayout.CinzelRegular();
            t.text = text; t.fontSize = Mathf.Max(22, size); t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = anchor; t.color = color; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            UISharedFoundation.ApplyTextShadow(t);
            return t;
        }

        private void Build(RectTransform panel, PackReceiptResult result, CardDatabase db, Text title, Text subtitle, Text progress,
            Button continueBtn, Button openCollectionBtn, Button skipBtn, Button drawAgainBtn = null, string drawAgainReason = null)
        {
            // 1. the dimmed Shop behind: a dark full-screen scrim (about 0.75), no extra backdrop; the old full-screen frame art is gone.
            Image dim = panel.parent != null ? panel.parent.GetComponent<Image>() : null;
            if (dim != null) dim.color = new Color(0f, 0f, 0f, 0.995f);      // R4: darker, so the kit's square-backed crest / dragon art does not show as boxes over the dimmed Shop
            Image panelImg = panel.GetComponent<Image>();
            if (panelImg != null) { panelImg.sprite = null; panelImg.color = new Color(0f, 0f, 0f, 0.004f); }

            // 2. framed panel (ring over the solid fill), crest and side dragons: first siblings so everything else draws above them
            Image dragonR = Add(panel, "PO_DragonRight", "PO_Panel_Dragon_Right", new Rect(1653f, 172f, 212f, 212f), true);
            Image dragonL = Add(panel, "PO_DragonLeft", "PO_Panel_Dragon_Left", new Rect(83f, 195f, 187f, 189f), true);
            Image crest = Add(panel, "PO_Crest", "PO_TitleOrnament_DragonCrest", new Rect(792f, 63f, 367f, 138f), true);
            crest.type = Image.Type.Filled; crest.fillMethod = Image.FillMethod.Vertical; crest.fillOrigin = 0; crest.fillAmount = 0.8f;      // P2665: the source PNG is cut at its top edge with leftover art strips: the top 20 percent is not drawn, so the crest starts clean
            Image ring = Add(panel, "PO_PanelRing", "PO_Panel_FrameRing", new Rect(143f, 147f, 1662f, 895f), true);
            Image fill = Add(panel, "PO_PanelFill", "PO_Panel_Fill_Solid", new Rect(172f, 172f, 1608f, 838f), true);
            // z order of the first siblings: fill, ring, crest, dragons (the last SetAsFirstSibling is the lowest)
            fill.transform.SetAsFirstSibling();
            // R4-5: no black plate behind the reveal (owner round 4): the solid fill is off, the scrim above is the only dimming, and a procedural burst + glow sit behind the card.
            fill.gameObject.SetActive(false); ring.gameObject.SetActive(false);      // R4 audit 6: no dark frame plane either: the scrim is the only dimming
            BuildBurst(panel);

            // R4: the two dragon corner pieces are cropped rectangles with hard edges: not drawn
            dragonR.gameObject.SetActive(false); dragonL.gameObject.SetActive(false);
            // 3. title / subtitle / progress strips
            StyleText(title, 56, true, new Color(1f, 0.9f, 0.62f)); Place(title, new Rect(440f, 196f, 1040f, 84f));
            Add(panel, "PO_SubtitleStrip", "PO_SubtitleStrip_Empty", new Rect(505f, 282f, 976f, 34f)).gameObject.SetActive(false);      // R4: the strip and the faint subtitle line behind the counter read as a ghost rectangle
            StyleText(subtitle, 22, false, new Color(0.95f, 0.92f, 0.8f)); Place(subtitle, new Rect(420f, 284f, 1080f, 40f));
            subtitle.horizontalOverflow = HorizontalWrapMode.Wrap; subtitle.verticalOverflow = VerticalWrapMode.Truncate; subtitle.enabled = false; subtitle.gameObject.SetActive(false);      // R4: the whole object (the ghost rectangle is the subtitle's own backing)
            // CR-211 (8): Counter_Revealed (REVEALED | ring with the number | OF n); the runner's progress sentence is parsed into it and its tap hint shows under it
            Rect counter = new Rect(796f, 320f, 328f, 80f);
            Add(panel, "PO_RevealedCounter", "C3:Counter_Revealed", counter).transform.SetSiblingIndex(5);
            PlateField cr = PlateTextField.Load("Counter_Revealed", "ring_well", "UI/plate_text_fields_cards3dv1"), cl = PlateTextField.Load("Counter_Revealed", "label_left", "UI/plate_text_fields_cards3dv1"), cq = PlateTextField.Load("Counter_Revealed", "label_right", "UI/plate_text_fields_cards3dv1");
            Rect F(PlateField f) => new Rect(counter.x + f.x0 * counter.width, counter.y + f.y0 * counter.height, (f.x1 - f.x0) * counter.width, (f.y1 - f.y0) * counter.height);
            Label(panel, "PO_CounterLeft", StringTable.T("packopenkitview.revealed", "REVEALED"), F(cl), 22, TextAnchor.MiddleCenter, true, new Color(0.96f, 0.88f, 0.62f)).resizeTextForBestFit = true;
            _counterNum = Label(panel, "PO_CounterNumber", "0", F(cr), 22, TextAnchor.MiddleCenter, true, new Color(0.96f, 0.88f, 0.62f));
            _counterRight = Label(panel, "PO_CounterRight", StringTable.T("packopenkitview.of_0", "OF 0"), F(cq), 22, TextAnchor.MiddleCenter, true, new Color(0.96f, 0.88f, 0.62f));
            foreach (Text ct in new[] { _counterNum, _counterRight }) { ct.resizeTextForBestFit = true; ct.resizeTextMinSize = 18; ct.resizeTextMaxSize = 22; ct.horizontalOverflow = HorizontalWrapMode.Wrap; }
            _hint = Label(panel, "PO_RevealHint", string.Empty, new Rect(660f, 858f, 600f, 34f), 22, TextAnchor.MiddleCenter, false, new Color(0.95f, 0.92f, 0.8f));
            StyleText(progress, 22, true, new Color(0.96f, 0.88f, 0.62f)); Place(progress, new Rect(643f, 344f, 689f, 40f));
            progress.horizontalOverflow = HorizontalWrapMode.Overflow; progress.enabled = false;      // the runner keeps writing it; the counter shows its numbers

            // 4. the cards: the existing tiles (the runner's) restyled; a dragon back behind each one
            Transform draws = panel.Find("DrawScroll/Viewport/DrawContent");
            if (draws != null) BuildCards(panel, draws, result, db);

            // 5. centre medallion + the two buttons on the kit plates (disabled look until every card is revealed, then tinted and the lock hidden)
            bool hasSecond = openCollectionBtn != null;
            if (hasSecond && drawAgainBtn == null) Add(panel, "PO_CentreMedallion", "PO_CentreMedallion_Dragon", new Rect(891f, 868f, 138f, 186f));      // CR-211 (8): the medallion sits between the two buttons only; a single Continue keeps its label clear
            Rect primary = drawAgainBtn != null ? new Rect(710f, 900f, 500f, 96f) : hasSecond ? PrimaryRect : new Rect(632f, 888f, 656f, 102f);
            StyleButton(continueBtn, "PO_Button_Primary_Empty", primary, new Color(0.055f, 0.105f, 0.165f, 1f));      // R4-5: the navy of the plate itself, not a black square
            if (hasSecond) StyleButton(openCollectionBtn, "PO_Button_Secondary_Empty", drawAgainBtn != null ? new Rect(1240f, 900f, 500f, 96f) : SecondaryRect, new Color(0.055f, 0.105f, 0.165f, 1f));
            if (drawAgainBtn != null)
            {
                StyleButton(drawAgainBtn, "PO_Button_Secondary_Empty", new Rect(180f, 900f, 500f, 96f), new Color(0.055f, 0.105f, 0.165f, 1f));
                if (!string.IsNullOrEmpty(drawAgainReason)) Label(panel, "PO_DrawAgainReason", drawAgainReason, new Rect(180f, 998f, 500f, 32f), 22, TextAnchor.MiddleCenter, false, new Color(1f, 0.6f, 0.5f));      // why it is disabled
            }
            if (skipBtn != null)
            {
                // Skip keeps its handler; it moves clear of the Continue plate to the panel's top-right.
                PackOpenGeometry.Place((RectTransform)skipBtn.transform, panel, SkipSlot);
                Image skipImg = skipBtn.GetComponent<Image>(); if (skipImg != null) skipImg.preserveAspect = false;      // R4: the plate filled only a 24 px strip (SKIP was clipped)
                foreach (Text skipLabel in skipBtn.GetComponentsInChildren<Text>(true)) { skipLabel.fontSize = 26; skipLabel.resizeTextForBestFit = false; skipLabel.horizontalOverflow = HorizontalWrapMode.Wrap; skipLabel.verticalOverflow = VerticalWrapMode.Truncate; skipLabel.alignment = TextAnchor.MiddleCenter; }
            }
            FixLayerOrder(panel);
        }

        private RectTransform _burstRays;
        private Rect _heroRect = new Rect(704f, 470f, 230f, 356f);
        private Image _bannerImage; private Text _bannerText; private CanvasGroup _tile0Group; private float _bannerT;

        /// <summary>R4-5: a procedural burst (soft rays) and radial glow behind the high-pull card; no art file, built from two generated sprites. The rays turn slowly (see Update).</summary>
        private void BuildBurst(RectTransform panel)
        {
            Rect center = new Rect(960f - 1f, 650f - 1f, 2f, 2f);      // R4 audit 6: behind the card row
            Image glow = Add(panel, "PO_BurstGlow", null, new Rect(center.center.x - 620f, center.center.y - 620f, 1240f, 1240f), true);
            glow.sprite = ProceduralBurstSprite(false); glow.color = new Color(1f, 0.82f, 0.45f, 0.55f); glow.preserveAspect = true;
            Image rays = Add(panel, "PO_BurstRays", null, new Rect(center.center.x - 760f, center.center.y - 760f, 1520f, 1520f), true);
            rays.sprite = ProceduralBurstSprite(true); rays.color = new Color(1f, 0.9f, 0.6f, 0.38f); rays.preserveAspect = true;
            _burstRays = rays.rectTransform;
            _burstGlow = glow.rectTransform;
            Image vig = Add(panel, "PO_Vignette", null, new Rect(0f, 0f, 1920f, 1080f), true);
            vig.sprite = ProceduralVignetteSprite(); vig.color = new Color(0f, 0f, 0f, 0.85f); vig.type = Image.Type.Simple; vig.preserveAspect = false;
            _vignette = vig.rectTransform;
        }

        private RectTransform _burstGlow, _vignette;

        /// <summary>R4-5 layer order (bottom to top): dimmed backdrop (the overlay scrim) > vignette > chest > burst (glow, rays) > card frame > card art > glow ring > labels > HIGH PULL banner > buttons.
        /// The chest is created by the overlay presenter before this view binds, so the burst is moved to sit directly ABOVE it.</summary>
        private void FixLayerOrder(RectTransform panel)
        {
            if (_vignette != null) _vignette.SetAsFirstSibling();
            Transform chest = panel.Find(PackOpenOverlayPresenter.ChestName);
            if (chest != null && _burstGlow != null && _burstRays != null)
            {
                _burstGlow.SetSiblingIndex(chest.GetSiblingIndex());
                _burstRays.SetSiblingIndex(_burstGlow.GetSiblingIndex());
            }
        }

        private static Sprite _vignetteSprite;
        private static Sprite ProceduralVignetteSprite()
        {
            if (_vignetteSprite != null) return _vignetteSprite;
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.45f) / 0.95f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(d * d * 255f, 0f, 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            _vignetteSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            return _vignetteSprite;
        }

        private static Sprite _burstSprite, _glowSprite;

        private static Sprite ProceduralBurstSprite(bool rays)
        {
            if (rays ? _burstSprite != null : _glowSprite != null) return rays ? _burstSprite : _glowSprite;
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float fall = Mathf.Clamp01(1f - d); fall *= fall;
                    float a = fall;
                    if (rays)
                    {
                        float ang = Mathf.Atan2(dy, dx);
                        float spoke = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 7f)), 6f);      // 14 soft rays
                        a = fall * spoke * (d < 0.12f ? d / 0.12f : 1f);
                    }
                    px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(a * 255f, 0f, 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            if (rays) _burstSprite = sp; else _glowSprite = sp;
            return sp;
        }

        private static void StyleText(Text t, int size, bool bold, Color color)
        {
            if (t == null) return;
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : HomeArtBoundLayout.CinzelRegular();
            t.fontSize = Mathf.Max(22, size); t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; t.color = color;
            t.resizeTextForBestFit = false;
            UISharedFoundation.ApplyTextShadow(t);
        }

        private static void Place(Text t, Rect px)
        {
            if (t == null) return;
            DeckShellKit.Place(t.rectTransform, new Vector4(px.x, px.y, px.width, px.height));
        }

        private void StyleButton(Button b, string plateSprite, Rect px, Color lockPatchColor)
        {
            if (b == null) return;
            PackOpenGeometry.Place((RectTransform)b.transform, (RectTransform)b.transform.parent, px);
            Image plate = b.GetComponent<Image>();
            plate.sprite = S(plateSprite); plate.type = Image.Type.Simple; plate.preserveAspect = false;
            plate.color = plate.sprite != null ? DisabledTint : new Color(0.2f, 0.3f, 0.35f, 1f);
            b.transition = Selectable.Transition.None;
            // the plates are cut with a lock baked in: a flat patch of the plate tone hides it once the button is enabled
            GameObject patch = new GameObject("LockPatch", typeof(RectTransform), typeof(Image));
            patch.transform.SetParent(b.transform, false);
            RectTransform pr = (RectTransform)patch.transform;
            pr.anchorMin = new Vector2(0.03f, 0.12f); pr.anchorMax = new Vector2(0.15f, 0.88f); pr.offsetMin = pr.offsetMax = Vector2.zero;
            Image pi = patch.GetComponent<Image>(); pi.color = lockPatchColor; pi.raycastTarget = false; patch.SetActive(false);
            // label: Cinzel on the plate, right of the lock
            foreach (Text label in b.GetComponentsInChildren<Text>(true))
            {
                label.font = HomeArtBoundLayout.CinzelBold(); label.fontSize = 28; label.fontStyle = FontStyle.Bold; label.color = new Color(0.9f, 0.9f, 0.88f);
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 22; label.resizeTextMaxSize = 30;
                label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
                RectTransform lr = label.rectTransform;
                lr.anchorMin = new Vector2(0.19f, 0.1f); lr.anchorMax = new Vector2(0.96f, 0.9f); lr.offsetMin = lr.offsetMax = Vector2.zero;
            }
            foreach (Transform child in b.transform)
                if (child.name != "Text" && child.name != "LockPatch" && child.GetComponent<Text>() == null) child.gameObject.SetActive(false); // generic scrim etc.
            _buttons.Add(new KitButton { Button = b, Plate = plate, LockPatch = patch });
        }

        private void BuildCards(RectTransform panel, Transform draws, PackReceiptResult result, CardDatabase db)
        {
            int n = draws.childCount;
            // the scroll stops clipping and laying out: tiles are placed by hand, over the whole panel
            Transform scroll = panel.Find("DrawScroll");
            if (scroll != null)
            {
                Image si = scroll.GetComponent<Image>(); if (si != null) si.color = Color.clear;
                RectTransform sr = (RectTransform)scroll; sr.anchorMin = Vector2.zero; sr.anchorMax = Vector2.one; sr.offsetMin = sr.offsetMax = Vector2.zero;
                ScrollRect scr = scroll.GetComponent<ScrollRect>(); if (scr != null) scr.enabled = false;
                Mask m = scroll.Find("Viewport")?.GetComponent<Mask>(); if (m != null) m.enabled = false;
                Image vi = scroll.Find("Viewport")?.GetComponent<Image>(); if (vi != null) vi.color = Color.clear;
            }
            GridLayoutGroup grid = draws.GetComponent<GridLayoutGroup>(); if (grid != null) grid.enabled = false;
            ContentSizeFitter fit = draws.GetComponent<ContentSizeFitter>(); if (fit != null) fit.enabled = false;
            RectTransform dr = (RectTransform)draws; dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one; dr.offsetMin = dr.offsetMax = Vector2.zero;

            // R4 audit 6: ONE row of every card with spacing (the old hero card + second row overlapped each other and the ring): card 0 is still tagged HIGH PULL
            // above it; REVEALED n OF m sits above the row (y 320-400), the row stands at y 470-840, the buttons start at y 888, so nothing crosses.
            const float rowAreaX = 180f, rowAreaW = 1560f, rowTop = 470f, rowMaxH = 370f, gapX = 24f;
            float cw = Mathf.Min(230f, (rowAreaW - gapX * Mathf.Max(0, n - 1)) / Mathf.Max(1, n));
            float ch = Mathf.Min(rowMaxH, cw * 1.55f); cw = Mathf.Min(cw, ch / 1.55f);
            float rowW = n * cw + Mathf.Max(0, n - 1) * gapX, rowX0 = rowAreaX + (rowAreaW - rowW) * 0.5f;
            _heroRect = new Rect(rowX0, rowTop, cw, ch);

            for (int i = 0; i < n; i++)
            {
                RectTransform tile = (RectTransform)draws.GetChild(i);
                CanvasGroup tg = tile.GetComponent<CanvasGroup>();
                Rect r = new Rect(rowX0 + i * (cw + gapX), rowTop, cw, ch);
                tile.anchorMin = new Vector2(r.xMin / 1920f, 1f - r.yMax / 1080f); tile.anchorMax = new Vector2(r.xMax / 1920f, 1f - r.yMin / 1080f);
                tile.offsetMin = tile.offsetMax = Vector2.zero; tile.pivot = new Vector2(0.5f, 0.5f);

                // the generic tile art becomes the real card face; the ownership / pity tags stay (22 px) above the card
                Image ti = tile.GetComponent<Image>(); ti.sprite = null; ti.color = Color.clear;
                ResolvedPackDraw draw = result.Draws[Mathf.Min(i, result.Draws.Count - 1)];
                Card cardData = db != null ? db.GetCard(draw.CardId) : null;
                foreach (string old in new[] { "Art", "Name", "Meta" }) { Transform o = tile.Find(old); if (o != null) o.gameObject.SetActive(false); }
                GameObject face = new GameObject("KitFace", typeof(RectTransform));
                face.transform.SetParent(tile, false); face.transform.SetAsFirstSibling();
                RectTransform fr = (RectTransform)face.transform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
                CardFaceKitV2.Build(fr, r.size, new CardFaceSpec
                {
                    Card = cardData, Name = cardData != null ? cardData.DisplayName : draw.CardId,
                    Cost = cardData != null ? cardData.ResourceCost : 0, Attack = cardData != null ? cardData.Attack : 0, Health = cardData != null ? cardData.Health : 0,
                    Art = db != null && cardData != null ? db.GetArt(cardData) : null, Style = CardFaceStyle.Grid,
                });
                {   // P2690: a metal frame stays on every revealed card (the dragon back that framed it fades away with the flip)
                    var mf = new GameObject("PO_MetalFrame", typeof(RectTransform), typeof(Image)); mf.transform.SetParent(tile, false); mf.transform.SetSiblingIndex(face.transform.GetSiblingIndex());      // behind the face, so the cost diamond stays above it
                    RectTransform mfr = (RectTransform)mf.transform; mfr.anchorMin = Vector2.zero; mfr.anchorMax = Vector2.one; mfr.offsetMin = new Vector2(-8f, -8f); mfr.offsetMax = new Vector2(8f, 8f);
                    Image mfi = mf.GetComponent<Image>(); mfi.sprite = S("PO_CardBack_FrameRing"); mfi.preserveAspect = false; mfi.raycastTarget = false; mfi.enabled = mfi.sprite != null;
                }
                foreach (string tagName in new[] { "Ownership", "Tag" })
                {
                    Transform t = tile.Find(tagName); if (t == null) continue;
                    Text tt = t.GetComponent<Text>(); tt.fontSize = 22; tt.font = HomeArtBoundLayout.CinzelBold(); tt.horizontalOverflow = HorizontalWrapMode.Overflow;
                    RectTransform trt = (RectTransform)t; trt.anchorMin = new Vector2(0f, 0f); trt.anchorMax = new Vector2(1f, 0f); trt.pivot = new Vector2(0.5f, 1f); trt.anchoredPosition = new Vector2(0f, -2f); trt.sizeDelta = new Vector2(0f, 30f);      // P2665: under the card (one per card)      // R4: NEW / ownership tag ABOVE the card, not over its level badge
                    t.SetAsLastSibling();
                }

                // the dragon back behind the tile (visible until the tile is revealed)
                {
                    GameObject b = new GameObject("PO_CardBack_" + i, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                    b.transform.SetParent(panel, false);
                    b.transform.SetSiblingIndex(draws.parent.parent.GetSiblingIndex());
                    DeckShellKit.Place((RectTransform)b.transform, new Vector4(r.x, r.y, r.width, r.height));
                    Image bi = b.GetComponent<Image>(); bi.sprite = S("C3:CardBack_Orb_Steel") ?? S("C3:Card_Back_Socket") ?? S("PO_CardBack_Dragon_Full"); bi.preserveAspect = false; bi.raycastTarget = false;
                    bi.color = bi.sprite != null ? Color.white : new Color(0.1f, 0.12f, 0.16f, 1f);
                    _backs.Add(new BackSlot { Rect = (RectTransform)b.transform, Group = b.GetComponent<CanvasGroup>(), TileGroup = tg, TileRect = tile });
                }
            }

            // HIGH PULL: the tag sits above card 0 (no ring, no stat plates: the card face already shows ATK / HP)
            Rect tagBox = new Rect(_heroRect.center.x - 120f, _heroRect.y - 84f, 240f, 66f);      // P2690: wider, and clear above the card frame
            _bannerImage = Add(panel, "PO_HighPullTag", "C3:Tag_HighPull", tagBox);
            PlateField tf = PlateTextField.Load("Tag_HighPull", "label", "UI/plate_text_fields_cards3dv1");
            Text tagText = Label(panel, "PO_HighPullTagText", StringTable.T("packopenkitview.high_pull", "HIGH PULL"), new Rect(tagBox.x + tf.x0 * tagBox.width, tagBox.y + tf.y0 * tagBox.height, (tf.x1 - tf.x0) * tagBox.width, (tf.y1 - tf.y0) * tagBox.height), 22, TextAnchor.MiddleCenter, true, new Color(1f, 0.92f, 0.62f));
            tagText.resizeTextForBestFit = true; tagText.resizeTextMinSize = 18; tagText.resizeTextMaxSize = 22; tagText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bannerText = tagText;      // R4-5: the banner fades in (350 ms) once the first card has landed; it starts hidden
            if (_bannerImage != null) _bannerImage.color = new Color(1f, 1f, 1f, 0f);
            tagText.color = new Color(tagText.color.r, tagText.color.g, tagText.color.b, 0f);
            _tile0Group = n > 0 ? draws.GetChild(0).GetComponent<CanvasGroup>() : null;
        }

        /// <summary>The Counter_Revealed numbers and the tap hint, read from the runner's progress sentence (also callable from EditMode, where Update never runs).</summary>
        public void SyncCounter()
        {
            if (_progress != null && _counterNum != null)
            {
                string line = _progress.text ?? string.Empty;
                var m = System.Text.RegularExpressions.Regex.Match(line, @"Revealed (\d+) of (\d+)");
                if (m.Success) { _counterNum.text = m.Groups[1].Value; _counterRight.text = StringTable.F("packopenkitview.of", "OF {0}", m.Groups[2].Value); }
                else if (line.StartsWith("All ")) { var a = System.Text.RegularExpressions.Regex.Match(line, @"All (\d+)"); _counterNum.text = a.Success ? a.Groups[1].Value : "1"; _counterRight.text = "OF " + _counterNum.text; }
                else if (line.Length > 0) { _counterNum.text = "1"; _counterRight.text = StringTable.T("packopenkitview.of_1", "OF 1"); }
                int dot = line.IndexOf('·');
                if (_hint != null) _hint.text = dot >= 0 ? line.Substring(dot + 1).Trim() : string.Empty;
            }
        }

        public static void SyncCounterForTests(Transform overlayRoot) { PackOpenKitView v = overlayRoot != null ? overlayRoot.GetComponent<PackOpenKitView>() : null; if (v != null) v.SyncCounter(); }

        private void Update()
        {
            SyncCounter();
            if (_bannerImage != null && _bannerText != null)
            {
                bool landed = _tile0Group != null && _tile0Group.alpha >= 0.99f;
                _bannerT = landed ? Mathf.Min(PackOpenRevealRunner.BannerFadeSeconds, _bannerT + Time.unscaledDeltaTime) : 0f;
                float ba = MotionPolicy.ReduceMotion ? (landed ? 1f : 0f) : _bannerT / PackOpenRevealRunner.BannerFadeSeconds;
                _bannerImage.color = new Color(1f, 1f, 1f, ba);
                Color tc = _bannerText.color; _bannerText.color = new Color(tc.r, tc.g, tc.b, ba);
            }
            if (_burstRays != null) _burstRays.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 6f);      // R4-5: the burst turns slowly
            // dragon backs: visible while the chest is playing and until their tile is revealed; the tile fades / widens in as the back fades (the flip)
            bool opening = _runner != null && _runner.IsOpeningForTests;
            foreach (BackSlot b in _backs)
            {
                if (b.Group == null || b.TileGroup == null) continue;
                float tileAlpha = b.TileGroup.alpha;
                b.Group.alpha = opening ? 0f : Mathf.Clamp01(1f - tileAlpha);
                float sx = Mathf.Clamp(1f - tileAlpha * 0.9f, 0.1f, 1f);
                b.Rect.localScale = new Vector3(sx, 1f, 1f);
            }
            // buttons: disabled look until enabled, then the plate is tinted bright and the baked lock is covered
            foreach (KitButton kb in _buttons)
            {
                if (kb.Button == null) continue;
                bool on = kb.Button.interactable;
                kb.Plate.color = on ? Color.white : DisabledTint;
                // P2690: the baked padlock is painted out of the two plate PNGs (the flat colour patch never matched them), so there is nothing to cover
            }
        }
    }
}
