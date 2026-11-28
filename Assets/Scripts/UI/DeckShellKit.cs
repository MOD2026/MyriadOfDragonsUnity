using System;
using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum DeckShellTab { Cards, Formation, Collection }

    /// <summary>MS-23 / owner decision D42: the one three-tab Deck Builder shell CARDS / FORMATION / COLLECTION on the approved kits (KIT_DECK_BUILDER_V1 and
    /// KIT_COLLECTION_V1, imported unchanged under Resources/UI/DeckBuilderKit). COLLECTION = DeckBuilderPresenter, CARDS = CollectionPresenter, FORMATION = the
    /// existing pre-battle formation entry (Home's To Battle route; nothing is duplicated here). A missing sprite draws nothing, never a black box.</summary>
    public static class DeckShellKit
    {
        private const string Cards3DRoot = "UI/Cards3DV1/pieces/";
        public const string Root = "UI/DeckBuilderKit/";
        public const string TabNameCards = "Tab_Cards", TabNameFormation = "Tab_Formation", TabNameCollection = "Tab_Collection";

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> Cache = new System.Collections.Generic.Dictionary<string, Sprite>();
        public static readonly Color PanelFill = new Color(0.035f, 0.05f, 0.075f, 0.92f);
        public static readonly Color Gold = new Color(1f, 0.89f, 0.62f, 1f);
        public static readonly Color Ivory = new Color(0.93f, 0.90f, 0.80f, 1f);

        // Tab slots (left, top, width, height) in 1920x1080 px: the approved plates sit side by side from x 668 to 1264.
        // MS-32: moved left and spaced (8 px gaps) so the labels do not touch and the full wallet strip (x 1148-1872) never overlaps the row.
        // MS-44 (UX60): wider plates so each tab carries its icon and label; the row ends at x 1136, clear of the wallet strip (x 1148-1872).
        public static readonly Vector4 CardsSlot = new Vector4(224f, 34f, 296f, 66f);
        public static readonly Vector4 FormationSlot = new Vector4(532f, 34f, 296f, 66f);
        public static readonly Vector4 CollectionSlot = new Vector4(840f, 34f, 296f, 66f);
        public const float TabIconInset = 52f;

        /// <summary>Accent per tab (UX60): CARDS gold, FORMATION teal, DECK crimson.</summary>
        public static Color AccentFill(DeckShellTab tab) => tab == DeckShellTab.Cards ? new Color(0.62f, 0.43f, 0.10f, 1f)
            : tab == DeckShellTab.Formation ? new Color(0.06f, 0.40f, 0.44f, 1f) : new Color(0.50f, 0.09f, 0.12f, 1f);
        public static Color AccentLabel(DeckShellTab tab) => tab == DeckShellTab.Cards ? new Color(1f, 0.92f, 0.68f, 1f)
            : tab == DeckShellTab.Formation ? new Color(0.80f, 1f, 0.97f, 1f) : new Color(1f, 0.86f, 0.82f, 1f);
        /// <summary>The backdrop tile tinted with the tab accent, so the three tabs differ at a glance.</summary>
        public static Color BackdropTint(DeckShellTab tab) => tab == DeckShellTab.Cards ? new Color(0.96f, 0.86f, 0.64f, 1f)
            : tab == DeckShellTab.Formation ? new Color(0.58f, 0.86f, 0.86f, 1f) : new Color(0.92f, 0.56f, 0.56f, 1f);
        private static string TabIconSprite(DeckShellTab tab) => tab == DeckShellTab.Cards ? "Collection_BigCard_RarityHex"
            : tab == DeckShellTab.Formation ? "F_LaneBonus_Hexagon" : "F_Deck_Icon";

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out Sprite s) && s != null) return s;
            if (name == "C_GridPanel_FrameRing")
            {
                // CR-630: the tab panel frame is Settings3DV1 Panel_Section_Blue (535 x 152) as a 9-slice: the four gold corner ornaments (62 x 48 px) keep their own size, only the plain edges and the centre stretch
                Sprite blue = Resources.Load<Sprite>("UI/Settings3DV1/pieces/Panel_Section_Grey");      // CR-637: the grey piece (neutral borders); the interior is not drawn (see SkinPanel), so only its gold frame shows
                if (blue != null)
                {
                    s = Sprite.Create(blue.texture, blue.rect, new Vector2(0.5f, 0.5f), blue.pixelsPerUnit, 0u, SpriteMeshType.FullRect, new Vector4(62f, 48f, 62f, 48f));
                    s.name = "Panel_Section_Grey_9slice"; Cache[name] = s; return s;
                }
            }
            s = Resources.Load<Sprite>(Root + name);
            Cache[name] = s;
            return s;
        }

        private static Image AddCards3D(Transform parent, string name, string sprite, Vector4 box)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, box);
            Image image = go.GetComponent<Image>();
            image.sprite = Resources.Load<Sprite>(Cards3DRoot + System.IO.Path.GetFileNameWithoutExtension(sprite)); // Resources paths carry no extension (a ".png" name loaded nothing)
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = image.sprite != null;
            if (image.sprite == null) Debug.LogWarning("[Cards3DV1] Missing sprite '" + sprite + "'.");
            return image;
        }

        // ---- WH-49: measured text fields (UI/plate_text_fields_cards3dv1.json, fractions of the plate, top-left origin) and the Lineup arena cells ----

        public const string Cards3DFields = "UI/plate_text_fields_cards3dv1";
        public const string LineupArenaPiece = "Lineup_Arena_3x3_Baked";

        /// <summary>The nine floor cells of Lineup_Arena_3x3_Baked in piece px (top-left origin), rows top to bottom (the three banners: swords, shield, bow), columns left to right.
        /// Measured on the 765x461 piece; they do not overlap.</summary>
        public static readonly Rect[,] LineupCells =
        {
            { new Rect(218f, 68f, 110f, 77f), new Rect(345f, 68f, 107f, 77f), new Rect(463f, 68f, 117f, 77f) },
            { new Rect(198f, 160f, 124f, 87f), new Rect(340f, 160f, 120f, 87f), new Rect(478f, 160f, 130f, 87f) },
            { new Rect(185f, 265f, 133f, 85f), new Rect(338f, 265f, 132f, 85f), new Rect(485f, 265f, 133f, 85f) },
        };

        /// <summary>The arena piece at its natural size at a canvas top-left (never raycast).</summary>
        public static Image AddLineupArena(Transform parent, Vector2 topLeft)
        {
            Sprite sp = Resources.Load<Sprite>(Cards3DRoot + LineupArenaPiece + ".png");
            if (sp == null) sp = Resources.Load<Sprite>(Cards3DRoot + LineupArenaPiece);
            return AddCards3D(parent, "LineupArenaV1", LineupArenaPiece + ".png", new Vector4(topLeft.x, topLeft.y, sp != null ? sp.rect.width : 765f, sp != null ? sp.rect.height : 461f));
        }

        // ---- CR-164: the Lineup screen on Lineup3DV1: the empty arena backdrop, five standing figures on its floor, and a 3x3 grid of cells over it ----
        public const string Lineup3DRoot = "UI/Lineup3DV1/pieces/";
        public const float LineupFloorY = 790f;

        /// <summary>Lineup3DV1 manifest rows: piece, composition scale, floor_contact_y_px and native height; left edge on the canvas (1920 px, inside the 48 px safe area, the dragon overlapping its neighbours by 60 px = 9.6 percent).</summary>
        private static readonly (string piece, float scale, float contactY, float x)[] LineupFigures =
        {
            ("Figure_Knight", 0.7889f, 639f, 56f), ("Figure_Mage", 0.7889f, 681f, 330f), ("Figure_Dragon", 0.42f, 856f, 570f), ("Figure_Lion", 0.7889f, 593f, 1135f), ("Figure_Archer", 0.7889f, 596f, 1490f),
        };

        /// <summary>The Lineup backdrop as the screen's Background.</summary>
        public static bool BindLineupBackdrop(Image background)
        {
            Sprite sp = EmpireSpriteLoader.Load(Lineup3DRoot + (MotionPolicy.ReduceMotion ? "Backdrop_Study_ReducedMotion" : "Backdrop_Study")) ?? EmpireSpriteLoader.Load(Lineup3DRoot + "Backdrop_Study");
            if (background == null || sp == null) return false;
            background.sprite = sp; background.type = Image.Type.Simple; background.preserveAspect = false; background.color = Color.white; background.raycastTarget = false;
            return true;
        }

        /// <summary>The five figures standing on the arena floor (feet on <see cref="LineupFloorY"/>); drawn first so the board controls sit over them; never raycast.</summary>
        public static void AddLineupFigures(Transform parent)
        {
            var group = new GameObject("Lineup3DV1Figures", typeof(RectTransform));
            group.transform.SetParent(parent, false); UISharedFoundation.StretchFull((RectTransform)group.transform);
            foreach (var f in LineupFigures)
            {
                Sprite sp = EmpireSpriteLoader.Load(Lineup3DRoot + f.piece);
                if (sp == null) continue;
                float w = sp.rect.width * f.scale, h = sp.rect.height * f.scale;
                float top = LineupFloorY - f.contactY * f.scale;      // the piece's lowest opaque row lands on the floor line
                var go = new GameObject(f.piece, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(group.transform, false);
                Place((RectTransform)go.transform, new Vector4(f.x, top, w, h));
                Image img = go.GetComponent<Image>(); img.sprite = sp; img.preserveAspect = false; img.raycastTarget = false;
            }
        }

        /// <summary>A plain translucent dark strip behind text that sits on the busy arena backdrop (no sprite, never raycast).</summary>
        public static void AddScrim(Transform parent, string name, Vector4 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false); Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>(); img.color = new Color(0.02f, 0.04f, 0.08f, 0.55f); img.raycastTarget = false;
        }

        /// <summary>Cell (row 0 = FRONT .. 2 = BACK, col 0..2) of the 3x3 board on the floor: 150 x 100, 20 px gutters.</summary>
        /// <summary>CR-170: Board_Stone_3x3 (1166x806) at 0.69 scale, left of the right column and above the tray; the nine slot rects are the piece's own measured slot_1..9 fractions
        /// (plate_text_fields_lineup3dv1.json; row 0 = BACK = slot_1..3, row 2 = FRONT = slot_7..9), tuned with a capture.</summary>
        public static readonly Rect LineupBoardRect = new Rect(120f, 190f, 987f, 562f);      // CR-190b: Board_Slab_Teal (1161x661) at 0.85
        private static readonly float[][] LineupSlotFractions =      // Board_Slab_Teal cell_1_1..cell_3_3 (row 0 = BACK at the top, row 2 = FRONT)
        {
            new[] { 0.2722f, 0.1135f, 0.4048f, 0.2526f }, new[] { 0.4617f, 0.115f, 0.5883f, 0.2526f }, new[] { 0.646f, 0.115f, 0.7786f, 0.2526f },
            new[] { 0.2438f, 0.3222f, 0.3928f, 0.4871f }, new[] { 0.4548f, 0.3238f, 0.5952f, 0.4871f }, new[] { 0.6572f, 0.3222f, 0.8053f, 0.4871f },
            new[] { 0.2119f, 0.5673f, 0.3798f, 0.767f }, new[] { 0.4453f, 0.5673f, 0.6038f, 0.767f }, new[] { 0.6701f, 0.5658f, 0.8363f, 0.767f },
        };
        public static Rect Lineup3DCell(int row, int col)
        {
            float[] f = LineupSlotFractions[row * 3 + col];
            return new Rect(LineupBoardRect.x + f[0] * LineupBoardRect.width, LineupBoardRect.y + f[1] * LineupBoardRect.height, (f[2] - f[0]) * LineupBoardRect.width, (f[3] - f[1]) * LineupBoardRect.height);
        }

        /// <summary>A Lineup3DV1 / Chrome3DV1 piece placed in a canvas box (never raycast).</summary>
        public static Image AddPiece(Transform parent, string name, string resource, Vector4 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>(); img.sprite = EmpireSpriteLoader.Load(resource); img.preserveAspect = false; img.raycastTarget = false; img.enabled = img.sprite != null;
            return img;
        }

        /// <summary>The stone board piece (never raycast).</summary>
        public static void AddLineupBoard(Transform parent)
        {
            var go = new GameObject("Lineup3DV1Board", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, new Vector4(LineupBoardRect.x, LineupBoardRect.y, LineupBoardRect.width, LineupBoardRect.height));
            Image img = go.GetComponent<Image>(); img.sprite = EmpireSpriteLoader.Load(Lineup3DRoot + "Board_Slab_Teal"); img.preserveAspect = false; img.raycastTarget = false; img.enabled = img.sprite != null;
        }

        /// <summary>A NamePlate_Normal under a slot with its name in the piece's own label field (18 px minimum, best-fit).</summary>
        public static Text AddLineupNamePlate(Transform parent, string name, string label, Rect slot)
        {
            float w = slot.width * 1.7f, h = w * 179f / 586f, x = slot.center.x - w * 0.5f, y = slot.yMax + 30f;      // below the slot frame's own bottom ornament
            var go = new GameObject("NamePlate_" + name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, new Vector4(x, y, w, h));
            Image img = go.GetComponent<Image>(); img.sprite = EmpireSpriteLoader.Load(Lineup3DRoot + "NamePlate_Normal"); img.preserveAspect = false; img.raycastTarget = false; img.enabled = img.sprite != null;
            PlateField lf = PlateTextField.Load("NamePlate_Normal", "label", "UI/plate_text_fields_lineup3dv1");
            var tg = new GameObject("T_" + name, typeof(RectTransform), typeof(Text));
            tg.transform.SetParent(parent, false);
            Place((RectTransform)tg.transform, new Vector4(x + lf.x0 * w, y + lf.y0 * h, (lf.x1 - lf.x0) * w, (lf.y1 - lf.y0) * h));
            Text t = tg.GetComponent<Text>(); t.font = HomeArtBoundLayout.CinzelRegular() ?? HomeArtBoundLayout.CinzelBold(); t.fontStyle = FontStyle.Normal; t.text = label; t.alignment = TextAnchor.MiddleCenter; t.color = Ivory; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 20; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>The mock's cell names, top row = BACK (far), bottom row = FRONT (near), columns Left / Center / Right.</summary>
        public static string LineupCellName(Lane lane, int col) => (lane == Lane.Back ? "Back" : lane == Lane.Middle ? "Mid" : "Front") + (col == 0 ? " " + StringTable.T("deckshellkit.left", "Left") : col == 1 ? " " + StringTable.T("deckshellkit.center", "Center") : " " + StringTable.T("deckshellkit.right", "Right"));

        /// <summary>The cell's display row: the mock stands BACK at the top, FRONT at the bottom.</summary>
        public static int LineupRowFor(int laneIndex, int laneCount) => laneIndex;      // CR-197: FRONT on the top row, BACK at the bottom, as in UX60 Formation (and as Battle draws the lanes)

        public static Rect LineupCellOnCanvas(Vector2 arenaTopLeft, int row, int col)
        {
            Rect c = LineupCells[row, col];
            return new Rect(arenaTopLeft.x + c.x, arenaTopLeft.y + c.y, c.width, c.height);
        }

        /// <summary>Text in ONE measured field of a Cards3DV1 plate: anchors from the JSON (y flipped to bottom-left), Cinzel, best-fit between 18 px and <paramref name="size"/>
        /// (22 px or larger by default), wrap inside the rect, never spilling.</summary>
        public static Text AddFieldText(Transform plate, string plateName, string field, string text, int size, Color color, bool bold = true, TextAnchor anchor = TextAnchor.MiddleCenter, string fieldsResource = null)
        {
            var go = new GameObject("T_" + field, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(plate, false);
            PlateField f = PlateTextField.Load(plateName, field, fieldsResource ?? Cards3DFields);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(f.x0, 1f - f.y1); rt.anchorMax = new Vector2(f.x1, 1f - f.y0);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            Text t = go.GetComponent<Text>();
            t.font = bold ? HomeArtBoundLayout.CinzelBold() : HomeArtBoundLayout.CinzelRegular();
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

        public static void HideLegacyPanelChrome(Transform root, params string[] names)
        {
            if (root == null || names == null) return;
            foreach (string name in names)
            {
                Transform panel = root.Find(name);
                if (panel == null) continue;
                foreach (Image image in panel.GetComponentsInChildren<Image>(true))
                    if (image != null && image.name != "Btn_Back_Rail") image.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        public static void Place(RectTransform rect, Vector4 box)
        {
            rect.anchorMin = new Vector2(box.x / 1920f, 1f - (box.y + box.w) / 1080f);
            rect.anchorMax = new Vector2((box.x + box.z) / 1920f, 1f - box.y / 1080f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>A kit piece at a canvas box (left, top, width, height); non-raycast. Frame rings are 9-sliced (borders set in the import).</summary>
        public static Image Add(Transform parent, string name, string sprite, Vector4 box, bool sliced = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>();
            Sprite sp = Get(sprite);
            img.sprite = sp;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = false;
            img.color = sp != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A kit piece (or flat fill when <paramref name="sprite"/> is null) stretched over its parent; first sibling when <paramref name="behind"/>.</summary>
        public static Image AddStretch(Transform parent, string name, string sprite, bool sliced, Color? fill = null, bool behind = true)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            if (behind) go.transform.SetAsFirstSibling();
            UISharedFoundation.StretchFull((RectTransform)go.transform);
            Image img = go.GetComponent<Image>();
            if (sprite != null)
            {
                Sprite sp = Get(sprite);
                img.sprite = sp;
                img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
                img.color = sp != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            else img.color = fill ?? PanelFill;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Panel chrome stretched over an existing panel object: navy fill below, gold ring above (both behind the panel's own content).</summary>
        public static void SkinPanel(Image panelImage, string ringSprite)
        {
            if (panelImage == null) return;
            panelImage.sprite = null;
            panelImage.color = new Color(0f, 0f, 0f, 0f);
            Image ring = AddStretch(panelImage.transform, "KitRing", ringSprite, true);
            // CR-637: the frame draws only its gold border (centre not drawn); the interior is the flat dark navy KitFill below. The royal-blue interior of the 535 x 152 art was stretched over the whole 1000 x 900 panel and showed vertical streaks.
            if (ringSprite == "C_GridPanel_FrameRing" && ring != null) ring.fillCenter = false;
            AddStretch(panelImage.transform, "KitFill", null, false);
        }

        /// <summary>Puts a kit plate on an existing button image (label and handler untouched).</summary>
        public static void SkinButton(Image image, string sprite, bool sliced)
        {
            Sprite sp = image != null ? Get(sprite) : null;
            if (sp == null) return;
            image.sprite = sp;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.color = Color.white;
        }

        /// <summary>CR-158: a button plate from the Cards3DV1 kit (Evolution_Button_Gold / _Silver), drawn simple (the piece is one baked plate); the button keeps its label text.</summary>
        public static void SkinCards3DButton(Image image, string piece)
        {
            if (image == null) return;
            Sprite sp = EmpireSpriteLoader.Load("UI/Cards3DV1/pieces/" + piece);
            if (sp == null) return;
            image.sprite = sp; image.type = Image.Type.Simple; image.preserveAspect = false; image.color = Color.white;
        }

        /// <summary>Colour-tint transitions that leave a kit plate's own colours alone (white normal, a dimmed grey when disabled).</summary>
        public static void NeutralTint(Button b)
        {
            if (b == null) return;
            b.transition = Selectable.Transition.ColorTint;
            ColorBlock c = b.colors; c.normalColor = Color.white; c.highlightedColor = new Color(1f, 1f, 0.92f); c.pressedColor = new Color(0.85f, 0.85f, 0.85f); c.selectedColor = Color.white; c.disabledColor = new Color(0.6f, 0.6f, 0.6f, 1f); c.colorMultiplier = 1f;
            b.colors = c;
        }

        public static Image AddFill(Transform parent, string name, Vector4 box, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, box);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Panel = navy fill under a gold frame ring (the ring interiors are transparent).</summary>
        public static void AddPanel(Transform parent, string name, string ringSprite, Vector4 box)
        {
            AddFill(parent, name + "Fill", box, PanelFill);
            Add(parent, name + "Ring", ringSprite, box, true);
        }

        /// <summary>The login-style hall plate (Age screen only; it carries the plate's own empty fields and button well). The Cards and Deck tabs use <see cref="BindBackdrop(Image, DeckShellTab)"/>.</summary>
        public static void BindBackdrop(Image background)
        {
            if (background == null) return;
            Sprite cleanHall = Resources.Load<Sprite>("UI/CleanPlates3DV1/pieces/Plate_Hall_Clean");
            if (cleanHall == null) return;
            background.sprite = cleanHall;
            background.type = Image.Type.Simple;
            background.preserveAspect = false;
            background.color = Color.white;
        }

        public const string CardsBackdropResource = "UI/Cards3DV1/Cards_Backdrop_1920x1080", DeckBackdropResource = "UI/Cards3DV1/pieces/Backdrop_Deck_1920x1080";

        /// <summary>The ONE backdrop of a tab, from the Cards3DV1 kit: the library study for CARDS (and for FORMATION, until the lineup backdrop replaces it) and the clean map library for DECK. A missing sprite falls back to the dark stone tile.</summary>
        public static void BindBackdrop(Image background, DeckShellTab tab)
        {
            if (background == null) return;
            Sprite sp = Resources.Load<Sprite>(tab == DeckShellTab.Collection ? DeckBackdropResource : CardsBackdropResource);
            if (sp != null)
            {
                background.sprite = sp; background.type = Image.Type.Simple; background.preserveAspect = false; background.color = Color.white;
                return;
            }
            Sprite tile = Get("DarkStone_Tile_1024x512_seamless");
            if (tile == null) return;
            background.sprite = tile;
            background.type = Image.Type.Tiled;
            Color tint = BackdropTint(tab);
            background.color = new Color(tint.r * 0.8f, tint.g * 0.8f, tint.b * 0.8f, 1f);
        }

        /// <summary>The tab icon (a kit piece), left of the label inside the plate; non-raycast.</summary>
        public static void AddTabIcon(Transform tab, DeckShellTab which)
        {
            Sprite sp = Get(TabIconSprite(which));
            if (sp == null) return;
            GameObject ic = new GameObject("TabIcon", typeof(RectTransform), typeof(Image));
            ic.transform.SetParent(tab, false);
            RectTransform r = (RectTransform)ic.transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(14f, 0f);
            r.sizeDelta = new Vector2(38f, 38f);
            Image i = ic.GetComponent<Image>();
            i.sprite = sp; i.preserveAspect = true; i.raycastTarget = false;
        }

        /// <summary>The three tab plates. Names Tab_Cards / Tab_Formation / Tab_Collection (the third can be renamed so a screen keeps its own route name); the selected tab shows its label in gold and is not a control.</summary>
        public static Transform BuildTabs(Transform parent, DeckShellTab selected, UnityAction onCards, UnityAction onFormation, UnityAction onCollection, bool includeCollection = true, string collectionTabName = null)
        {
            GameObject host = new GameObject("DeckShellTabs", typeof(RectTransform));
            host.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull((RectTransform)host.transform);
            // CR-190: ONE Chrome3DV1 TabTrio strip carries the three tabs; each tab is a transparent hit area over one of its measured slots (the strip's own lit middle slot shows when LINEUP is selected)
            const float stripX = 250f, stripY = 17f, stripH = 100f, stripW = stripH * 898f / 147f;
            var strip = new GameObject("TabTrioStrip", typeof(RectTransform), typeof(Image));
            strip.transform.SetParent(host.transform, false);
            Place((RectTransform)strip.transform, new Vector4(stripX, stripY, stripW, stripH));
            Image stripImg = strip.GetComponent<Image>(); stripImg.sprite = EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/" + (selected == DeckShellTab.Formation ? "TabTrio_Selected" : "TabTrio_Normal")); stripImg.raycastTarget = false; stripImg.preserveAspect = false; stripImg.enabled = stripImg.sprite != null;
            float[][] sl = { new[] { 0.0768f, 0.3061f, 0.3307f, 0.7823f }, new[] { 0.3385f, 0.3129f, 0.6604f, 0.7823f }, new[] { 0.6704f, 0.3061f, 0.9243f, 0.7823f } };
            Vector4 Slot(int i) => new Vector4(stripX + sl[i][0] * stripW, stripY + sl[i][1] * stripH, (sl[i][2] - sl[i][0]) * stripW, (sl[i][3] - sl[i][1]) * stripH);
            if (selected != DeckShellTab.Formation)
            {   // CR-1498 (P1498): the strip art only has a lit MIDDLE slot (FORMATION). CARDS and DECK get the same lit slot: that slot's pixels from TabTrio_Selected, nine-sliced over the selected tab's own slot
                {   // CR-1513 (P1513 item 1): the sliced strip pixels carried a baked ghost of the FORMATION label that smudged CARDS / DECK. The lit slot is now plain: a translucent blue fill and a thin gold rim, no text pixels; the label is drawn on top of it
                    Vector4 sl0 = Slot(selected == DeckShellTab.Cards ? 0 : 2);
                    var hl = new GameObject("TabSelectedLit", typeof(RectTransform), typeof(Image));
                    hl.transform.SetParent(host.transform, false);
                    Place((RectTransform)hl.transform, new Vector4(sl0.x + 3f, sl0.y + 3f, sl0.z - 6f, sl0.w - 6f));
                    Image hi = hl.GetComponent<Image>(); hi.color = new Color(0.10f, 0.34f, 0.88f, 0.60f); hi.raycastTarget = false;
                    var rm = new GameObject("TabSelectedRim", typeof(RectTransform), typeof(Image));
                    rm.transform.SetParent(host.transform, false);
                    Place((RectTransform)rm.transform, new Vector4(sl0.x, sl0.y, sl0.z, sl0.w));
                    Image ri = rm.GetComponent<Image>(); ri.sprite = CardFaceKitV2.ThinBorder(); ri.type = Image.Type.Sliced; ri.color = new Color(1f, 0.82f, 0.35f, 0.95f); ri.raycastTarget = false;
                }
            }
            AddTab(host.transform, TabNameCards, StringTable.T("deckshellkit.cards", "CARDS"), Slot(0), selected == DeckShellTab.Cards, null, null, onCards, DeckShellTab.Cards);
            AddTab(host.transform, TabNameFormation, StringTable.T("deckshellkit.formation", "FORMATION"), Slot(1), selected == DeckShellTab.Formation, null, null, onFormation, DeckShellTab.Formation);
            if (includeCollection)
                AddTab(host.transform, string.IsNullOrEmpty(collectionTabName) ? TabNameCollection : collectionTabName, StringTable.T("deckshellkit.deck", "DECK"), Slot(2), selected == DeckShellTab.Collection, null, null, onCollection, DeckShellTab.Collection);
            return host.transform;
        }

        private static Sprite _slotNormal, _slotLit;
        /// <summary>CR-1688 item 6: one tab slot of the Chrome3DV1 TabTrio art (the middle slot of TabTrio_Normal, or of TabTrio_Selected when lit) as a nine-sliced sprite, so another screen's tabs wear the same frame art as CARDS / FORMATION / DECK. Null when the art is missing.</summary>
        public static Sprite TabSlotSprite(bool lit)
        {
            ref Sprite cache = ref (lit ? ref _slotLit : ref _slotNormal);
            if (cache != null) return cache;
            Sprite src = EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/" + (lit ? "TabTrio_Selected" : "TabTrio_Normal"));
            if (src == null) return null;
            Rect sr = src.rect;
            Rect r = new Rect(sr.x + 0.3385f * sr.width, sr.y + (1f - 0.7823f) * sr.height, (0.6604f - 0.3385f) * sr.width, (0.7823f - 0.3129f) * sr.height);
            if (r.xMax > sr.xMax || r.yMax > sr.yMax) return null;
            try { cache = Sprite.Create(src.texture, r, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(40f, 20f, 40f, 20f)); }
            catch (System.ArgumentException) { return null; }
            cache.hideFlags = HideFlags.HideAndDontSave; return cache;
        }

        private static Sprite _litSlot;
        /// <summary>CR-1498: the lit middle slot of the TabTrio_Selected strip as its own sliced sprite (border 40 / 20 px keeps the end ornaments undistorted when it is laid over a narrower slot).</summary>
        private static Sprite LitSlot()
        {
            if (_litSlot != null) return _litSlot;
            Sprite src = EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/TabTrio_Selected");
            if (src == null) return null;
            Rect sr = src.rect;
            Rect r = new Rect(sr.x + 0.3385f * sr.width, sr.y + (1f - 0.7823f) * sr.height, (0.6604f - 0.3385f) * sr.width, (0.7823f - 0.3129f) * sr.height);
            _litSlot = Sprite.Create(src.texture, r, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(40f, 20f, 40f, 20f));
            _litSlot.hideFlags = HideFlags.HideAndDontSave; return _litSlot;
        }

        private static void AddTab(Transform parent, string name, string label, Vector4 slot, bool selected, string selectedSprite, string idleSprite, UnityAction action, DeckShellTab which)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, slot);
            Image img = go.GetComponent<Image>();
            // MS-44: the active tab wears its accent (a flat accent fill under a gold frame ring); idle tabs keep the dark kit plate.
            img.sprite = null; img.type = Image.Type.Simple; img.preserveAspect = false; img.color = new Color(0f, 0f, 0f, 0f);      // CR-190: the TabTrio strip is the plate
            if (false)
            {
                GameObject ringObj = new GameObject("AccentRing", typeof(RectTransform), typeof(Image));
                ringObj.transform.SetParent(go.transform, false);
                UISharedFoundation.StretchFull((RectTransform)ringObj.transform);
                Image ring = ringObj.GetComponent<Image>();
                Sprite ringSprite = Get("C_DescriptionPanel_FrameRing");
                ring.sprite = ringSprite; ring.type = Image.Type.Sliced; ring.raycastTarget = false;
                if (ringSprite == null) ring.color = new Color(1f, 1f, 1f, 0f);
            }
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.interactable = !selected; // the selected tab is a state accent, not a control
            if (action != null) btn.onClick.AddListener(action);

            GameObject lg = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lg.transform.SetParent(go.transform, false);
            UISharedFoundation.StretchFull((RectTransform)lg.transform);
            Text t = lg.GetComponent<Text>();
            t.text = label;
            t.font = HomeArtBoundLayout.CinzelBold();
            t.fontSize = 22; // 8 px gaps between plates + a 26 px label keep the three labels apart (MS-32)
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = selected ? AccentLabel(which) : Ivory;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            if (selected) t.color = new Color(1f, 0.9f, 0.55f);
        }
    }
}
