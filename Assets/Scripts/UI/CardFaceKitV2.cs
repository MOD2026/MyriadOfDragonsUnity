using System.Collections.Generic;
using MyriadOfDragons.Cards;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum CardFaceStyle
    {
        /// <summary>A card on a formation tile (about 107x160): rarity frame, no name band.</summary>
        Board,
        /// <summary>A card in the hand tray (about 100x140): the small hand frame, no name band.</summary>
        Hand,
        /// <summary>A card in a grid (Deck Builder, Collection, Cards tab): rarity frame with the name band.</summary>
        Grid,
    }

    public struct CardFaceSpec
    {
        public Card Card;
        public string Name;
        public int Cost, Attack, Health;
        public int EvolutionStep;
        public string Skill;
        public Sprite Art;
        public CardFaceStyle Style;
        public bool Selected, Locked, FaceDown;
    }

    /// <summary>
    /// THE card face (CR-26, KIT_CARD_FACE_V2): one renderer for every card on screen (Battle board and hand, Deck Builder, Collection, Cards tab).
    /// Game Rarity 1-7 maps to Rarity1_Iron .. Rarity7_Radiant (frame colour dominant; a separate glow layer behind rarities 5-7; a crown on 5-7).
    /// The portrait is cropped to the frame's window aspect (never stretched). Cost sits on the diamond (top left), attack on the sword plate (bottom
    /// left), health on the heart plate (bottom right); the name band exists only for <see cref="CardFaceStyle.Grid"/>. Rarity 7 is wider (wings): the
    /// frame is scaled so ITS window matches the others and the wings overhang. Every layer is non-raycast: the caller's button owns input.
    /// Presentation only: it reads the values it is given and never touches card data, deck rules or the save.
    /// </summary>
    public static class CardFaceKitV2
    {
        public const string ResourceRoot = "UI/CardKitV2/";
        public const string RootName = "CardTile";

        public static readonly string[] LayerNames =
        {
            "SelectedRing", "RarityGlow", "CardPortrait", "CardFrame", "CardCrown", "EvolutionStars", "EvolutionRibbon", "NameBand", "Name", "SkillLine", "SwordPlate", "HeartPlate", "CostDiamond", "Cost", "AtkStat", "HpStat",
            "LockedVeil",
        };

        // Piece, frame size, window rect in the frame (x0, y0, x1, y1; top-left origin), glow piece size (0 = none), from KIT_CARD_FACE_V2_MANIFEST.
        private struct FrameInfo
        {
            public string Piece; public int W, H, X0, Y0, X1, Y1; public int GlowW, GlowH;
        }

        private static readonly FrameInfo[] Frames =
        {
            new FrameInfo { Piece = "CF2_Rarity1_Iron_Frame", W = 222, H = 384, X0 = 25, Y0 = 29, X1 = 198, Y1 = 354 },
            new FrameInfo { Piece = "CF2_Rarity2_Copper_Frame", W = 228, H = 383, X0 = 24, Y0 = 28, X1 = 203, Y1 = 353 },
            new FrameInfo { Piece = "CF2_Rarity3_Emerald_Frame", W = 230, H = 400, X0 = 24, Y0 = 35, X1 = 205, Y1 = 367 },
            new FrameInfo { Piece = "CF2_Rarity4_Sapphire_Frame", W = 235, H = 404, X0 = 24, Y0 = 37, X1 = 210, Y1 = 370 },
            new FrameInfo { Piece = "CF2_Rarity5_Amethyst_Frame", W = 263, H = 432, X0 = 30, Y0 = 39, X1 = 235, Y1 = 388, GlowW = 359, GlowH = 528 },
            new FrameInfo { Piece = "CF2_Rarity6_Crimson_Frame", W = 269, H = 476, X0 = 37, Y0 = 65, X1 = 233, Y1 = 420, GlowW = 365, GlowH = 572 },
            new FrameInfo { Piece = "CF2_Rarity7_Radiant_Frame", W = 315, H = 509, X0 = 48, Y0 = 69, X1 = 267, Y1 = 444, GlowW = 411, GlowH = 605 },
        };

        private const string HandFramePiece = "CF2_HandCard_Frame_Small";
        private const int HandW = 167, HandH = 274, HandX0 = 14, HandY0 = 17, HandX1 = 152, HandY1 = 253;
        /// <summary>The window height of every frame, as a fraction of the tile height (the same for all rarities: the frames are scaled to match).</summary>
        public const float WindowHeightFraction = 0.80f;

        public static int ClampRarity(int rarity) => Mathf.Clamp(rarity, 1, 7);

        /// <summary>CR-516 (P516): rarity is never colour-only. Tiers 1-4 carry a one-letter badge (C common, U uncommon, R rare, E epic) in the face's existing EvolutionStars text layer; tiers 5-7 already have the crown and glow, so no letter. One helper for every place a card face is drawn (Collection, Deck, Formation, Pack open, Battle hand tile) and the Bazaar's rarity line.</summary>
        public static string RarityCue(int rarity)
        {
            int r = ClampRarity(rarity);
            return r == 1 ? "C" : r == 2 ? "U" : r == 3 ? "R" : r == 4 ? "E" : string.Empty;
        }

        /// <summary>The same cue for a rarity NAME ("common", "uncommon", "rare", "epic"; anything higher has none).</summary>
        public static string RarityCueForName(string rarity)
        {
            switch ((rarity ?? string.Empty).ToLowerInvariant()) { case "common": return "C"; case "uncommon": return "U"; case "rare": return "R"; case "epic": return "E"; default: return string.Empty; }
        }
        public static string RarityPiece(int rarity) => Frames[ClampRarity(rarity) - 1].Piece;
        public static bool HasCrown(int rarity) => ClampRarity(rarity) >= 5;
        public static bool HasGlow(int rarity) => ClampRarity(rarity) >= 5;

        public struct FaceLayout
        {
            public Rect Frame, Window, Glow, Crown, Diamond, Sword, Heart, NameBand, SwordText, HeartText;
            public int NumeralSize;
        }

        /// <summary>Layout in tile-local pixels (origin bottom-left, y up). Rects may extend past the tile: wings, crown and glow overhang by design.</summary>
        public static FaceLayout ComputeLayout(Vector2 size, int rarity, CardFaceStyle style)
        {
            FaceLayout l = ComputeLayout(size, rarity, style, WindowHeightFraction);
            if (style != CardFaceStyle.Board) return l;
            // CR-44: a board card must sit INSIDE its tile: scale the frame so the frame, crown, diamond and plates (the glow is a soft halo) fit the tile.
            Rect b = l.Frame;
            foreach (Rect r in new[] { l.Crown, l.Diamond, l.Sword, l.Heart }) b = Rect.MinMaxRect(Mathf.Min(b.xMin, r.xMin), Mathf.Min(b.yMin, r.yMin), Mathf.Max(b.xMax, r.xMax), Mathf.Max(b.yMax, r.yMax));
            if (!HasCrown(rarity)) b = Rect.MinMaxRect(Mathf.Min(l.Frame.xMin, Mathf.Min(l.Diamond.xMin, Mathf.Min(l.Sword.xMin, l.Heart.xMin))), l.Frame.yMin,
                Mathf.Max(l.Frame.xMax, Mathf.Max(l.Diamond.xMax, Mathf.Max(l.Sword.xMax, l.Heart.xMax))), Mathf.Max(l.Frame.yMax, l.Diamond.yMax));
            float f = Mathf.Min(1f, size.x / b.width, size.y / b.height);
            return f >= 0.999f ? l : ComputeLayout(size, rarity, style, WindowHeightFraction * f * 0.98f);
        }

        private static FaceLayout ComputeLayout(Vector2 size, int rarity, CardFaceStyle style, float windowFraction)
        {
            float W = size.x, H = size.y;
            var l = new FaceLayout();
            float s, fw, fh;
            int x0, y0, x1, y1;
            if (style == CardFaceStyle.Hand)
            {
                s = H / HandH; fw = HandW * s; fh = HandH * s; x0 = HandX0; y0 = HandY0; x1 = HandX1; y1 = HandY1;
            }
            else
            {
                FrameInfo f = Frames[ClampRarity(rarity) - 1];
                s = windowFraction * H / (f.Y1 - f.Y0); fw = f.W * s; fh = f.H * s; x0 = f.X0; y0 = f.Y0; x1 = f.X1; y1 = f.Y1;
                if (HasGlow(rarity))
                {
                    float gw = f.GlowW * s, gh = f.GlowH * s;
                    l.Glow = new Rect((W - gw) * 0.5f, (H - gh) * 0.5f, gw, gh);
                }
            }
            float left = (W - fw) * 0.5f, bottom = (H - fh) * 0.5f, top = bottom + fh;
            l.Frame = new Rect(left, bottom, fw, fh);
            l.Window = new Rect(left + x0 * s, top - y1 * s, (x1 - x0) * s, (y1 - y0) * s);
            float winW = l.Window.width;

            float plateW = 0.40f * winW, plateH = plateW * 110f / 254f;
            l.Sword = new Rect(l.Window.xMin - 0.01f * winW, l.Window.yMin + 0.012f * H, plateW, plateH);
            float heartW = plateW * 266f / 254f;
            l.Heart = new Rect(l.Window.xMax + 0.01f * winW - heartW, l.Window.yMin + 0.012f * H, heartW, plateH);
            l.SwordText = new Rect(l.Sword.x + 0.40f * l.Sword.width, l.Sword.y, 0.52f * l.Sword.width, l.Sword.height);
            l.HeartText = new Rect(l.Heart.x + 0.40f * l.Heart.width, l.Heart.y, 0.52f * l.Heart.width, l.Heart.height);

            float dW = 0.36f * fw, dH = dW * 160f / 152f;
            l.Diamond = new Rect(left + 0.165f * fw - dW * 0.5f, top - 0.075f * H - dH * 0.5f, dW, dH);

            float cW = 0.50f * fw;
            l.Crown = new Rect(left + (fw - cW) * 0.5f, top - 0.012f * H, cW, cW * 126f / 201f);

            float bW = 0.96f * fw, bH = bW * 101f / 520f;      // CR-622: Name_Band is 520 x 101 (it was drawn at 613 x 133 = 0.90 of its ratio)
            l.NameBand = new Rect(left + (fw - bW) * 0.5f, l.Window.yMin + plateH + 0.02f * H, bW, bH);

            l.NumeralSize = style == CardFaceStyle.Hand
                ? Mathf.Clamp(Mathf.RoundToInt(H * 0.14f), 18, 22)
                : Mathf.Clamp(Mathf.RoundToInt(H * 0.10f), 22, 30);
            return l;
        }

        /// <summary>CR-143: the part of the window a figure may use: above the name band (Grid) or the stat plates (others).</summary>
        public static Rect FigureWell(FaceLayout l, bool grid) => CardFaceArt.FigureRegion(l.Window, grid ? l.NameBand.yMax : Mathf.Max(l.Sword.yMax, l.Heart.yMax));

        private static Sprite Piece(string name) => Resources.Load<Sprite>(ResourceRoot + name);

        // CR-186: the grid / board faces wear the Cards3DV1 rarity frames and the Badge_Level_Ring (same outer size, so no layout moves)
        private static readonly string[] Frames3D = { "Frame_Rarity1_Iron", "Frame_Rarity2_Copper", "Frame_Rarity3_Emerald", "Frame_Rarity4_Sapphire", "Frame_Rarity5_Amethyst", "Frame_Rarity6_Crimson", "Frame_Rarity7_Radiant" };
        private static Sprite Piece3D(string name) => EmpireSpriteLoader.Load("UI/Cards3DV1/pieces/" + name);

        private static readonly Dictionary<string, Sprite> CropCache = new Dictionary<string, Sprite>();

        /// <summary>The art cropped to the window's aspect: full height, centred horizontally (never stretched). Null in, null out.</summary>
        public static Sprite CropToAspect(Sprite art, float aspect)
        {
            if (art == null || aspect <= 0f) return art;
            string key = art.name + "@" + art.rect.x + "," + art.rect.y + "," + art.rect.width + "x" + art.rect.height + ":" + Mathf.RoundToInt(aspect * 1000f);
            if (CropCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Rect r = art.rect;
            float artAspect = r.width / r.height;
            Rect crop = r;
            if (artAspect > aspect) { float w = r.height * aspect; crop = new Rect(r.x + (r.width - w) * 0.5f, r.y, w, r.height); }
            else { float h = r.width / aspect; crop = new Rect(r.x, r.y + (r.height - h), r.width, h); } // top-aligned: faces sit high
            Sprite sprite = Sprite.Create(art.texture, crop, new Vector2(0.5f, 0.5f), art.pixelsPerUnit);
            sprite.name = art.name + "_window";
            CropCache[key] = sprite;
            return sprite;
        }

        private static readonly Color[] HandTints =
        {
            new Color(0.85f, 0.85f, 0.88f), new Color(1f, 0.80f, 0.62f), new Color(0.70f, 1f, 0.78f), new Color(0.70f, 0.82f, 1f),
            new Color(0.84f, 0.70f, 1f), new Color(1f, 0.66f, 0.62f), new Color(1f, 0.92f, 0.62f),
        };

        private static readonly Sprite[] _backdrops = new Sprite[7];
        /// <summary>CR-1493: the rising-glow backdrop of a rarity 1-7: a 1 x 128 vertical gradient, near-black (top) to the locked rarity colour (<see cref="ColorSafety.RarityColor"/>), the bottom quarter solid so the stat plates sit on the pure colour.</summary>
        public static Sprite RarityBackdrop(int rarity)
        {
            int r = ClampRarity(rarity);
            if (_backdrops[r - 1] != null) return _backdrops[r - 1];
            const int n = 128; var tex = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            Color top = new Color(0.03f, 0.04f, 0.08f, 1f), bottom = ColorSafety.RarityColor(r);
            for (int y = 0; y < n; y++)
            {
                float u = y / (float)(n - 1);      // 0 at the bottom row, 1 at the top row (texture row 0 is the bottom)
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.25f) / 0.75f));
                tex.SetPixel(0, y, Color.Lerp(bottom, top, k));
            }
            tex.Apply(false, true);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, 1, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.HideAndDontSave; _backdrops[r - 1] = s; return s;
        }

        private static Sprite _thinBorder;
        /// <summary>CR-1427: a 16 x 16 sliced ring (2 px line) tinted by the caller: the thin neutral border of a tile.</summary>
        public static Sprite ThinBorder()
        {
            if (_thinBorder != null) return _thinBorder;
            const int n = 16; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int e = Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, e < 2 ? 1f : 0f));
            }
            tex.Apply(false, true);
            _thinBorder = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4f, 4f, 4f, 4f));
            _thinBorder.hideFlags = HideFlags.HideAndDontSave; return _thinBorder;
        }

        public static Color HandFrameTint(int rarity) => HandTints[ClampRarity(rarity) - 1];

        public static readonly Color LockedTint = new Color(0.42f, 0.42f, 0.46f, 1f);

        /// <summary>Builds one face under <paramref name="root"/> (which the caller has already sized to <paramref name="size"/>).</summary>
        public static void Build(RectTransform root, Vector2 size, CardFaceSpec spec)
        {
            if (spec.FaceDown) { BuildBack(root, size, spec.Selected); return; }

            int rarity = spec.Card != null ? spec.Card.Rarity : 1;
            FaceLayout l = ComputeLayout(size, rarity, spec.Style);
            bool hand = spec.Style == CardFaceStyle.Hand;
            bool grid = spec.Style == CardFaceStyle.Grid;
            Color dim = spec.Locked ? LockedTint : Color.white;
            Font font = HomeArtBoundLayout.CinzelBold() ?? MyriadOfDragons.UI.BodyFont.Regular();

            // The selection glow is the FIRST layer: it frames the card from behind (drawn over the face its solid centre would hide the art).
            Image ring = ImageLayer(root, "SelectedRing", Piece3D("Selection_Glow_Square"), size, Expand(l.Frame, 1.16f, 1.10f));
            ring.enabled = spec.Selected && ring.sprite != null;

            Image glow = ImageLayer(root, "RarityGlow", HasGlow(rarity) && !hand ? Piece(RarityPiece(rarity) + "_Glow") : null, size, l.Glow);
            glow.color = Color.clear;      // CR-1427: no halo behind the tile
            bool figureArt = CardFaceArt.IsFace(spec.Art);
            if (figureArt)
            {   // CR-1493 (P1493, owner-approved Option A "rising glow"): the RarityGlow layer (behind the figure, in front of the selection ring) carries a vertical gradient over the art window, near-black at the top to the rarity colour at the bottom; the name band and stat plates stay on top
                glow.sprite = RarityBackdrop(rarity); glow.enabled = glow.sprite != null; glow.type = Image.Type.Simple;
                glow.color = spec.Locked ? LockedTint : Color.white;
                Place(glow.rectTransform, size, l.Window);
            }

            // CR-143: a 3D figure is shown WHOLE (uniform scale, bottom-aligned on its slab) in the window ABOVE the stat plates / name band, so nothing covers it; other art keeps the window crop.
            bool figure = CardFaceArt.IsFace(spec.Art);
            Rect portraitRect = figure ? FigureWell(l, grid) : l.Window;
            // Figure sprites already carry the measured alpha crop.  Do not crop them a second time to
            // the window aspect: the deck/formation window is shorter than several approved figures,
            // and that second crop removes the head.  ApplyContain below preserves the whole figure.
            Image portrait = ImageLayer(root, "CardPortrait", figure ? spec.Art : CropToAspect(spec.Art, l.Window.width / l.Window.height), size, portraitRect);
            portrait.color = dim;
            portrait.preserveAspect = false; // already cropped to the window aspect
            if (figure) CardFaceArt.ApplyContain(portrait);
            if (figure && size.y >= 96f && spec.Card != null)
                FigureMotionRig.Attach(portrait, spec.Card.Id);

            Image frame = ImageLayer(root, "CardFrame", hand ? Piece(HandFramePiece) : ThinBorder(), size, l.Frame);      // CR-1427: no ornate rarity frame: a thin neutral border (the hand tile keeps its plain hand frame, untinted)
            if (!hand) frame.type = Image.Type.Sliced;
            Color neutral = hand ? Color.white : new Color(0.66f, 0.67f, 0.72f, 0.95f);
            frame.color = spec.Locked ? Color.Lerp(neutral, LockedTint, 0.6f) : neutral;

            Image crown = ImageLayer(root, "CardCrown", Piece("CF2_Crown"), size, l.Crown);
            crown.enabled = !hand && HasCrown(rarity) && crown.sprite != null;
            crown.color = Color.clear;      // CR-1427: no crown

            // Keep the face hierarchy stable for every card style. Clean-v2 base cards hide these
            // layers, but callers and audits still rely on the same ordered structure.
            string cue = RarityCue(rarity), starMarks = spec.EvolutionStep > 0 ? new string('*', Mathf.Clamp(spec.EvolutionStep, 1, 3)) : string.Empty;      // CR-516: rarity letter first, then the evolution marks
            string starsText = cue;      // CR-1120: the tile keeps only the small rarity pip (the letter); the evolution marks are not drawn on a tile
            Text stars = TextLayer(root, "EvolutionStars", starsText,
                20, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.22f), font, size,
                new Rect(l.Frame.x + l.Frame.width * 0.12f, l.Sword.yMax + 3f, l.Frame.width * 0.76f, 26f));
            stars.resizeTextForBestFit = true; stars.resizeTextMinSize = 18; stars.resizeTextMaxSize = 22;
            stars.enabled = false;      // CR-1427: no C / U / R letter: rarity is the colour of the name plate

            Text ribbon = TextLayer(root, "EvolutionRibbon", spec.EvolutionStep >= 3 ? "CROWN" : string.Empty,
                16, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.32f), font, size,
                new Rect(l.Frame.xMax - l.Frame.width * 0.30f, l.Frame.yMax - 26f, l.Frame.width * 0.28f, 22f));
            ribbon.enabled = false;      // CR-1120: no CROWN word on a tile

            Image band = ImageLayer(root, "NameBand", Piece3D("Name_Band"), size, l.NameBand);
            band.enabled = grid && band.sprite != null;
            Text name = TextLayer(root, "Name", spec.Name, 22, TextAnchor.MiddleCenter, new Color(0.95f, 0.94f, 0.84f), font, size,
                new Rect(l.NameBand.x + l.NameBand.width * 0.08f, l.NameBand.y, l.NameBand.width * 0.84f, l.NameBand.height));      // CR-609: wider window (was 72 percent of the band)
            name.resizeTextForBestFit = true; name.resizeTextMinSize = 14; name.resizeTextMaxSize = 22;      // CR-609: shrinks to 14 before it cuts a name ("MOUNTAI", "WEREWOL")
            name.verticalOverflow = VerticalWrapMode.Truncate;
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            name.enabled = false; band.enabled = false;      // CR-1120: a tile shows the portrait, the cost, ATK, HP and the rarity pip only: no name band, no name (the detail panel and the label under the grid carry it)

            Text skill = TextLayer(root, "SkillLine", string.IsNullOrEmpty(spec.Skill) ? string.Empty : "✦ " + spec.Skill,
                18, TextAnchor.MiddleCenter, new Color(0.92f, 0.9f, 0.72f), font, size,
                new Rect(l.NameBand.x + l.NameBand.width * 0.06f, l.NameBand.yMax, l.NameBand.width * 0.88f, Mathf.Max(26f, 0.055f * size.y)));      // CR-928: 26 px (it was 18)
            skill.resizeTextForBestFit = true; skill.resizeTextMinSize = 18; skill.resizeTextMaxSize = 18;
            skill.horizontalOverflow = HorizontalWrapMode.Wrap; skill.verticalOverflow = VerticalWrapMode.Overflow;
            skill.enabled = false;      // CR-1120: the skill text lives in the detail panel, never on a tile

            if (spec.EvolutionStep > 0) name.color = new Color(1f, 0.82f, 0.34f);

            ImageLayer(root, "SwordPlate", Piece("CF2_SwordPlate_Empty"), size, l.Sword).color = dim;
            ImageLayer(root, "HeartPlate", Piece("CF2_HeartPlate_Empty"), size, l.Heart).color = dim;
            Sprite ring3 = hand ? null : Piece3D("Badge_Level_Ring");
            Image diamond = ImageLayer(root, "CostDiamond", ring3 != null ? ring3 : Piece3D("Cost_Diamond"), size, l.Diamond); diamond.color = dim;
            if (ring3 != null) { Rect d = l.Diamond; float s = Mathf.Max(d.width, d.height) * 1.25f; Rect big = new Rect(d.center.x - s * 0.5f, d.center.y - s * 0.5f, s, s); Place(diamond.rectTransform, size, big); l.Diamond = new Rect(big.x + big.width * 0.2506f, big.y + big.height * (1f - 0.7348f), big.width * 0.4975f, big.height * 0.4974f); }      // the cost number sits in the centre of the ring (60 percent of the piece)

            Color numeral = new Color(0.97f, 0.95f, 0.88f);
            Text cost = TextLayer(root, "Cost", spec.Cost.ToString(), l.NumeralSize, TextAnchor.MiddleCenter, new Color(0.98f, 0.93f, 0.62f), font, size, GrowForDigits(l.Diamond, l.NumeralSize));
            Text atk = TextLayer(root, "AtkStat", spec.Attack.ToString(), l.NumeralSize, TextAnchor.MiddleCenter, numeral, font, size, GrowForDigits(l.SwordText, l.NumeralSize));      // CR-652: the field is grown (about its centre) to hold two digits at the font size: the audit measured 22x29 text in an 18x15 rect
            Text hp = TextLayer(root, "HpStat", spec.Health.ToString(), l.NumeralSize, TextAnchor.MiddleCenter, numeral, font, size, GrowForDigits(l.HeartText, l.NumeralSize));
            foreach (Text t in new[] { cost, atk, hp })
            {
                t.resizeTextForBestFit = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Truncate; // CR-1120: clipped to the rect; GrowForDigits makes the rect at least 1.35 x the font, so a numeral always fits
            }

            Image veil = ImageLayer(root, "LockedVeil", ArcaneUiSprites.SoftSurface(), size, l.Frame);
            veil.type = Image.Type.Sliced;
            veil.color = new Color(0f, 0f, 0f, 0.28f);
            veil.enabled = spec.Locked;
        }

        /// <summary>The card back (unknown / enemy cards), sized to fit the tile.</summary>
        public static void BuildBack(RectTransform root, Vector2 size, bool selected = false)
        {
            float h = Mathf.Min(size.y, size.x / (242f / 340f)), w = h * 242f / 340f;
            var rect = new Rect((size.x - w) * 0.5f, (size.y - h) * 0.5f, w, h);
            Image ring = ImageLayer(root, "SelectedRing", Piece3D("Selection_Glow_Square"), size, Expand(rect, 1.16f, 1.10f));
            ring.enabled = selected && ring.sprite != null;
            ImageLayer(root, "CardBack", Piece3D("CardBack_Full"), size, rect);
        }

        private static Rect Expand(Rect r, float sx, float sy)
        {
            float w = r.width * sx, h = r.height * sy;
            return new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h);
        }

        private static void Place(RectTransform rt, Vector2 size, Rect px)
        {
            rt.anchorMin = new Vector2(px.xMin / size.x, px.yMin / size.y);
            rt.anchorMax = new Vector2(px.xMax / size.x, px.yMax / size.y);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Image ImageLayer(Transform parent, string name, Sprite sprite, Vector2 size, Rect px)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image i = go.GetComponent<Image>();
            i.sprite = sprite;
            i.color = Color.white;
            i.enabled = sprite != null;
            i.preserveAspect = false;
            i.raycastTarget = false;
            if (px.width > 0f) Place(i.rectTransform, size, px);
            return i;
        }

        /// <summary>CR-652: a stat field at least 1.5 font-sizes wide (two digits) and 1.35 tall, grown about its centre so the glyphs do not move.</summary>
        private static Rect GrowForDigits(Rect r, int fontSize)
        {
            float w = Mathf.Max(r.width, fontSize * 1.5f), h = Mathf.Max(r.height, fontSize * 1.35f);
            return new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h);
        }

        private static Text TextLayer(Transform parent, string name, string content, int fontSize, TextAnchor anchor, Color color, Font font, Vector2 size, Rect px)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            go.AddComponent<TextSizeStep.NoScale>();      // CR-864: card art (numerals, names) is never scaled by the TEXT SIZE step
            Text t = go.GetComponent<Text>();
            t.text = content ?? string.Empty;
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;      // CR-1120: a tile text is clipped to its rect, never drawn outside the tile (CR-928 had made it Overflow and the skill line streamed out of the tiles)
            t.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(1f, -1f);
            Place(t.rectTransform, size, px);
            return t;
        }
    }
}
