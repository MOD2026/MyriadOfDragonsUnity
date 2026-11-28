using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Home, bound to the owner-approved Home artwork (Assets/Resources/UI/RevampV2Approved/Home/home_v2.png = 02_home.png,
    /// APPROVED_PRODUCTION; confirmed as the correct Home UI by the owner on 2026-09-29): Sovereign identity + level crest top-left,
    /// four-currency HUD, left rail (Quests, then runtime WORLD MAP / GUILD / SHOP plates, + menu), Events badge, scenic castle-and-dragon hub and the
    /// Story / Cards / Shop / Battle tile row are all the artwork itself. This class only adds what must be live and tappable:
    ///  - transparent, raycastable hit areas over each artwork control (the artwork and every cover are non-raycast);
    ///  - small opaque covers over the baked MOCK values (128.4K, 84.7K, 6,250, 9,310, "Dragonlord", "House Veylorn", 42, the red
    ///    count badges 3/1/2, the Shop badge and the "2D 18H" Events timer) so no invented number is ever shown - replaced by live text
    ///    where the profile has a real value, left blank where it has none (no notification counts or event timers exist yet).
    /// Rectangles are in the artwork's own 1672x941 pixels and mapped to the 1920x1080 reference canvas.
    /// </summary>
    public static class HomeArtBoundLayout
    {
        public const string ArtResource = "UI/RevampV2Approved/Home/home_v2";
        public const float SrcW = 1672f, SrcH = 941f;

        public readonly struct Control
        {
            public readonly string Name;
            public readonly Rect Src;   // x, y, width, height in artwork pixels (top-left origin)
            public Control(string name, float x0, float y0, float x1, float y1) { Name = name; Src = new Rect(x0, y0, x1 - x0, y1 - y0); }
        }

        public readonly struct Cover
        {
            public readonly string Name;
            public readonly Rect Src;
            public readonly Color Fill;
            public readonly bool Circle;
            /// <summary>When non-zero, the cover is a clone of the artwork this many artwork-pixels to the side (over a badge that straddles two textures a flat fill shows).</summary>
            public readonly float CloneDx;
            /// <summary>Vertical artwork-pixel offset of the clone source (with CloneDx).</summary>
            public readonly float CloneDy;
            public Cover(string name, float x0, float y0, float x1, float y1, int r, int g, int b, bool circle = false, float cloneDx = 0f, float cloneDy = 0f) { Name = name; Src = new Rect(x0, y0, x1 - x0, y1 - y0); Fill = new Color(r / 255f, g / 255f, b / 255f, 1f); Circle = circle; CloneDx = cloneDx; CloneDy = cloneDy; }
        }

        // ---- tappable artwork controls (names are the public test contract)
        public static readonly Control Identity = new Control("IdentityRoot", 18, 18, 412, 192);
        public static readonly Control Quests = new Control("HomeRail_Quests", 28, 232, 152, 352);
        // Rail slots 2-4 keep the artwork's slot rects but are runtime plates now (owner decision 2026-10-06 item 3): WORLD MAP (the former Inbox
        // slot), GUILD (the former Alliance slot) and SHOP (the former Profile slot). Profile opens from the avatar; Inbox lives in the Menu hub.
        public static readonly Control WorldMap = new Control("HomeRail_WorldMap", 28, 368, 152, 488);
        public static readonly Control Guild = new Control("HomeRail_Guild", 28, 504, 152, 624);
        public static readonly Control Shop = new Control("HomeRail_Shop", 28, 640, 152, 760);
        public static readonly Control Menu = new Control("HomeRail_Menu", 52, 812, 128, 888);
        /// <summary>MT-61: CHAT sits under SHOP, in the 86 px between the SHOP label and the baked MENU button (canvas y 850-925), as one compact row: bubble icon left, label right.</summary>
        public static readonly Control Chat = new Control("HomeRail_Chat", 14, 741, 157, 806);
        public static readonly Control Events = new Control("HomeEvents", 1512, 100, 1646, 296);
        public static readonly Control HudGold = new Control("HudPill_Gold", 888, 14, 1038, 78);
        public static readonly Control HudGems = new Control("HudPill_Gems", 1058, 14, 1200, 78);
        public static readonly Control HudStamina = new Control("HudPill_Stamina", 1214, 14, 1362, 78);
        public static readonly Control HudMaterials = new Control("HudPill_Materials", 1378, 22, 1526, 70); // 4th pill: Materials (display-only, no hit region)
        public static readonly Control HudPlus = new Control("HudPlus", 1544, 14, 1612, 78);
        /// <summary>The artwork-backed controls Home keeps: identity, HUD pills, Events and the left rail. The legacy
        /// STORY/CARDS/SHOP/BATTLE tile row and the chat box were retired; the four pillars and the Shop action are
        /// runtime controls (see <see cref="HomePrimaryLayout"/>).</summary>
        public static readonly Control[] ActiveControls =
        {
            Identity, Quests, WorldMap, Guild, Shop, Menu, Events, HudGold, HudGems, HudStamina, HudPlus,
        };

        /// <summary>Regions of the baked Home artwork that are still drawn (HUD strip, left rail, Events badge), in
        /// artwork pixels. Everything else - the old tile row, chat area and the middle - comes from the clean backdrop.</summary>
        public static readonly Rect[] KeptArtRegions =
        {
            new Rect(0f, 0f, 1672f, 200f),     // HUD band (one continuous sky: no patchwork seams)
            new Rect(0f, 200f, 180f, 741f),    // left rail incl. menu
            new Rect(1519f, 105f, 118f, 118f), // Events badge: the part below the HUD band is a circle crop (see AddKeptArtStrips), not a rectangle
        };

        // ---- covers over baked mock values (fill = measured median of the artwork around each mock value)
        public static readonly Cover[] Covers =
        {
            new Cover("Cover_GoldValue", 940, 30, 1030, 64, 27, 33, 37),
            new Cover("Cover_GemsValue", 1102, 30, 1182, 64, 27, 33, 37),
            new Cover("Cover_StaminaValue", 1264, 30, 1344, 64, 25, 31, 35),
            new Cover("Cover_MedalsValue", 1430, 30, 1502, 64, 17, 22, 25),
            new Cover("Cover_Level", 146, 142, 186, 174, 25, 27, 26),
            new Cover("Cover_HudPlus", 1544, 10, 1616, 82, 6, 11, 14), // MS-60: the baked "+" is removed; fill measured from the flat sky to its right (range <= 9 per channel)
            new Cover("Cover_BadgeEvents", 1608, 99.5f, 1644, 135.5f, 8, 13, 16, true),
        };

  public static readonly Rect NameText = new Rect(200, 18, 700, 90);
  public static readonly Rect HouseText = new Rect(200, 88, 420, 90);
  public static readonly Rect LevelText = new Rect(136, 128, 100, 100);
  public static readonly Rect GoldText = new Rect(940, 20, 180, 80);
  public static readonly Rect GemsText = new Rect(1102, 20, 180, 80);
  public static readonly Rect StaminaText = new Rect(1264, 20, 280, 150);
  public static readonly Rect MaterialsText = new Rect(1430, 20, 180, 80);

        /// <summary>Artwork pixels -> anchors on the 1920x1080 canvas.</summary>
        public static void Place(RectTransform rt, Rect src)
        {
            rt.anchorMin = new Vector2(src.xMin / SrcW, 1f - src.yMax / SrcH);
            rt.anchorMax = new Vector2(src.xMax / SrcW, 1f - src.yMin / SrcH);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>Reference-canvas (1920x1080, top-left) rectangle of an artwork rectangle - for tests.</summary>
        public static Rect ToCanvas(Rect src) =>
            new Rect(src.x * 1920f / SrcW, src.y * 1080f / SrcH, src.width * 1920f / SrcW, src.height * 1080f / SrcH);

        // ---- Home Kit V7 rail (owner-authorised 2026-10-08): the clean rail strip hides the baked rail icons/labels/badges, and each item is an approved
        // 96x96 icon over it with a runtime label. Everything below is 1920x1080 canvas pixels, top-left origin.
        public const string RailStripResource = "UI/RevampV2Approved/Home/Home_Rail_Background_Clean_186x800";
        /// <summary>Visible part of the strip: the strip is 186x800 but only its top 700 px (y 230-930) show, so the baked menu button (x 60-145, y 935-1020) stays visible.</summary>
        public static readonly Rect RailStripRect = new Rect(0f, 230f, 186f, 700f);
        public const float RailStripSourceHeight = 800f;
        public const float RailColumnCentreX = 101f;
        public const float RailIconSize = 96f;
        public static readonly float[] RailIconCentreY = { 332f, 484f, 634f, 770f };   // QUESTS, WORLD MAP, GUILD, SHOP (measured from the V7 proof)
        public static readonly float[] RailLabelCentreY = { 388f, 542f, 692f, 831f };
  public const float RailLabelHeight = 440f;
        public static readonly string[] RailIconResources =
        {
            "UI/RevampV2Approved/Home/Home_Rail_Quests_Unchanged_96x96",
            "UI/RevampV2Approved/Home/Home_Rail_WorldMap_ApprovedAlpha_96x96",
            "UI/RevampV2Approved/Home/Home_Rail_Guild_ApprovedAlpha_96x96",
            "UI/RevampV2Approved/Home/Home_Rail_Shop_ApprovedAlpha_96x96",
        };

        // ---- Cinzel (SIL OFL, owner decision D29) for the Home labels. It ships in Resources/Fonts (Cinzel-Regular.ttf / Cinzel-Bold.ttf, licence in OFL_Cinzel.txt), so it
        // renders without any installed OS font. Cinzel's lowercase letters ARE small capitals, so mixed-case text ("Story", "World Map") gives the approved art's
        // serif small-caps look directly in the legacy Text; no rich-text emulation is needed. Falls back to an OS serif only if the asset is missing.
        private static Font _cinzelRegular, _cinzelBold, _serifFallback;
        public static Font CinzelRegular() => _cinzelRegular != null ? _cinzelRegular : (_cinzelRegular = Resources.Load<Font>("Fonts/CinzelFigures-Regular") ?? Resources.Load<Font>("Fonts/Cinzel-Regular") ?? SerifFallback()      /* CR-1189: Cinzel with Inter digits: a 1 never reads as I (CinzelDecorative drew it as a lowercase i) */);
        public static Font CinzelBold() => _cinzelBold != null ? _cinzelBold : (_cinzelBold = Resources.Load<Font>("Fonts/CinzelDecorativeFigures-Bold") ?? Resources.Load<Font>("Fonts/CinzelDecorative-Bold") ?? SerifFallback());
        private static Font _buttonFont;
        public static Font ButtonFont() => _buttonFont != null ? _buttonFont : (_buttonFont = Resources.Load<Font>("Fonts/LilitaOne-Regular") ?? BodyFont.SemiBold());
        private static Font SerifFallback() =>
            _serifFallback != null ? _serifFallback : (_serifFallback = Font.CreateDynamicFontFromOSFont(new[] { StringTable.T("homeartboundlayout.palatino_linotype", "Palatino Linotype"), StringTable.T("homeartboundlayout.book_antiqua", "Book Antiqua"), "Georgia", "Cambria", StringTable.T("homeartboundlayout.times_new_roman", "Times New Roman"), "serif" }, 24));

        /// <summary>"WORLD MAP" -> "World Map": the first letter of each word upper-case, the rest lower-case, so Cinzel draws the rest as small capitals.</summary>
        public static string TitleCase(string text)
        {
            var sb = new System.Text.StringBuilder();
            string[] words = (text ?? string.Empty).ToLowerInvariant().Split(' ');
            for (int w = 0; w < words.Length; w++)
            {
                if (w > 0) sb.Append(' ');
                if (words[w].Length == 0) continue;
                sb.Append(char.ToUpperInvariant(words[w][0])).Append(words[w], 1, words[w].Length - 1);
            }
            return sb.ToString();
        }

        private static void PlacePx(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(x / 1920f, 1f - (y + h) / 1080f);
            rt.anchorMax = new Vector2((x + w) / 1920f, 1f - y / 1080f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>The clean rail background strip, clipped to its visible 186x700 (the full 186x800 sprite hangs from the top of the clip). Decoration only.</summary>
        /// <summary>CR-167: the rail background drawn ONLY behind the plates that exist (one clipped segment per plate, 14 px padding), not as one 700 px slab with nothing on it.</summary>
        public static void AddRailStripSegments(Transform parent, params Control[] plates)
        {
            Sprite strip = Resources.Load<Sprite>(RailStripResource);
            if (strip == null) return;
            foreach (Control c in plates)
            {
                Rect r = ToCanvas(c.Src);
                float top = r.y - 14f, h = r.height + 28f;
                GameObject clip = new GameObject("RailSegment_" + c.Name, typeof(RectTransform), typeof(RectMask2D));
                clip.transform.SetParent(parent, false);
                PlacePx(clip.GetComponent<RectTransform>(), RailStripRect.x, top, RailStripRect.width, h);
                GameObject art = new GameObject("Art", typeof(RectTransform), typeof(Image));
                art.transform.SetParent(clip.transform, false);
                RectTransform ar = art.GetComponent<RectTransform>();
                ar.anchorMin = new Vector2(0f, 1f); ar.anchorMax = new Vector2(0f, 1f); ar.pivot = new Vector2(0f, 1f);
                ar.anchoredPosition = new Vector2(0f, top - RailStripRect.y);
                ar.sizeDelta = new Vector2(RailStripRect.width, RailStripSourceHeight);
                Image img = art.GetComponent<Image>(); img.sprite = strip; img.preserveAspect = false; img.raycastTarget = false;
            }
        }

        public static void AddRailStrip(Transform parent)
        {
            Sprite strip = Resources.Load<Sprite>(RailStripResource);
            if (strip == null) return;
            GameObject clip = new GameObject("RailBackgroundStrip", typeof(RectTransform), typeof(RectMask2D));
            clip.transform.SetParent(parent, false);
            PlacePx(clip.GetComponent<RectTransform>(), RailStripRect.x, RailStripRect.y, RailStripRect.width, RailStripRect.height);
            GameObject art = new GameObject("Art", typeof(RectTransform), typeof(Image));
            art.transform.SetParent(clip.transform, false);
            RectTransform ar = art.GetComponent<RectTransform>();
            ar.anchorMin = new Vector2(0f, 1f); ar.anchorMax = new Vector2(0f, 1f); ar.pivot = new Vector2(0f, 1f);
            ar.anchoredPosition = Vector2.zero;
            ar.sizeDelta = new Vector2(RailStripRect.width, RailStripSourceHeight);
            Image img = art.GetComponent<Image>();
            img.sprite = strip;
            img.preserveAspect = false;
            img.raycastTarget = false;
        }

        /// <summary>Thin gold outline as four edge-line Images on the inside of <paramref name="panel"/> (the Outline effect tints the whole fill, which read as a brown box).</summary>
        public static void AddGoldEdgeLines(Transform panel, float thickness)
        {
            Color gold = new Color(0.72f, 0.58f, 0.3f, 0.9f);
            for (int e = 0; e < 4; e++)
            {
                GameObject line = new GameObject("PanelEdge_" + e, typeof(RectTransform), typeof(Image));
                line.transform.SetParent(panel, false);
                RectTransform r = line.GetComponent<RectTransform>();
                if (e == 0) { r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(0.5f, 1f); r.sizeDelta = new Vector2(0f, thickness); }
                else if (e == 1) { r.anchorMin = new Vector2(0f, 0f); r.anchorMax = new Vector2(1f, 0f); r.pivot = new Vector2(0.5f, 0f); r.sizeDelta = new Vector2(0f, thickness); }
                else if (e == 2) { r.anchorMin = new Vector2(0f, 0f); r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 0.5f); r.sizeDelta = new Vector2(thickness, 0f); }
                else { r.anchorMin = new Vector2(1f, 0f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(1f, 0.5f); r.sizeDelta = new Vector2(thickness, 0f); }
                r.anchoredPosition = Vector2.zero;
                Image i = line.GetComponent<Image>();
                i.color = gold;
                i.raycastTarget = false;
            }
        }

        /// <summary>A red circular count badge on a rail icon's top-right (the approved art's badge position). Returns the count Text; the badge object is
        /// the Text's parent, so a caller shows/hides it. Starts hidden: it is shown only when a real count is above zero.</summary>
        public static Text AddRailBadge(Transform parent, int railIndex)
        {
            GameObject badge = new GameObject("RailBadge_" + railIndex, typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(parent, false);
            const float size = 30f;
            PlacePx(badge.GetComponent<RectTransform>(), RailColumnCentreX + 44f - size * 0.5f, RailIconCentreY[railIndex] - 40f - size * 0.5f, size, size);
            Image bi = badge.GetComponent<Image>();
            bi.sprite = CircleSprite();
            bi.color = new Color(0.78f, 0.12f, 0.12f, 1f);
            bi.raycastTarget = false;
            Text t = UISharedFoundation.CreateText(badge.transform, "Count", "0", UITextRole.Body, TextAnchor.MiddleCenter, Color.white, false, new Vector2(size, size));
            t.fontSize = 18;
            t.fontStyle = FontStyle.Bold;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = Mathf.RoundToInt(size);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            UISharedFoundation.StretchFull(t.rectTransform);
            badge.SetActive(false);
            return t;
        }

        /// <summary>One rail item: the approved 96x96 icon and the runtime label, over the rail strip. Decoration only (non-raycast); the slot's hit region is
        /// added on top by <see cref="AddHit"/>. railIndex 0..3 = QUESTS, WORLD MAP, GUILD, SHOP.</summary>
        public static Text AddRailPlate(Transform parent, Control c, string label, int railIndex)
        {
            GameObject go = new GameObject("RailPlate_" + c.Name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull(go.GetComponent<RectTransform>());

            // Keep the live rail copy readable over the scenic artwork.  This is
            // an existing Chrome3D frame, used as a soft backing rather than a
            // new art treatment; icon and text are added after it so they remain
            // in front of the plate.
            GameObject labelPlate = new GameObject("LabelPlate", typeof(RectTransform), typeof(Image));
            labelPlate.transform.SetParent(go.transform, false);
             PlacePx(labelPlate.GetComponent<RectTransform>(), -8f, RailLabelCentreY[railIndex] - RailLabelHeight * 0.5f, 202f, RailLabelHeight);
            Image labelPlateImage = labelPlate.GetComponent<Image>();
            labelPlateImage.sprite = Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Tooltip_Frame");
            labelPlateImage.type = Image.Type.Sliced;
            labelPlateImage.color = new Color(0.015f, 0.025f, 0.05f, 0.72f);
            labelPlateImage.raycastTarget = false;

            Sprite icon = Resources.Load<Sprite>(RailIconResources[railIndex]);
            if (icon != null)
            {
                GameObject io = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                io.transform.SetParent(go.transform, false);
                PlacePx(io.GetComponent<RectTransform>(), RailColumnCentreX - RailIconSize * 0.5f, RailIconCentreY[railIndex] - RailIconSize * 0.5f, RailIconSize, RailIconSize);
                Image ii = io.GetComponent<Image>();
                ii.sprite = icon;
                ii.preserveAspect = true;
                ii.raycastTarget = false;
            }

            // Cinzel Regular (its lowercase = small caps), first letters at the QUESTS reference size (22).
            Text t = UISharedFoundation.CreateText(go.transform, "Label", TitleCase(label), UITextRole.Body, TextAnchor.MiddleCenter,
                new Color(0.95f, 0.90f, 0.79f), true, new Vector2(174f, RailLabelHeight));
            t.font = CinzelRegular();
             t.fontSize = 18;
            t.fontStyle = FontStyle.Normal;
             t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; // one line inside the widened rail label band
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(t);
             PlacePx(t.rectTransform, -8f, RailLabelCentreY[railIndex] - RailLabelHeight * 0.5f, 202f, RailLabelHeight);
            go.transform.SetAsLastSibling();
            return t;
        }

        public const string ChatIconAtlas = "UI/ChatSocialV1/chat_channel_icons_atlas_v1";
        /// <summary>The chat bubble cell (the 7th) of the approved channel-icon atlas, as a UV rect (the atlas is 1659 x 948 and not readable: a RawImage crops it on the GPU, no sprite is created).</summary>
        public static readonly Rect ChatIconUv = new Rect(1405f / 1659f, 1f - 595f / 948f, 250f / 1659f, 295f / 948f);

        /// <summary>MT-61: the CHAT rail item: the approved bubble icon from the channel-icon atlas, the label, and an unread dot (hidden). Returns the dot; the caller shows it only while the unread count is above zero.</summary>
        public static GameObject AddRailChatPlate(Transform parent, Control c, string label)
        {
            GameObject go = new GameObject("RailPlate_" + c.Name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            UISharedFoundation.StretchFull(go.GetComponent<RectTransform>());
            const float icon = 58f, cy = 888f;
            Texture2D atlas = Resources.Load<Texture2D>(ChatIconAtlas);
            if (atlas != null)
            {
                GameObject io = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                io.transform.SetParent(go.transform, false);
                PlacePx(io.GetComponent<RectTransform>(), 22f, cy - icon * 0.5f, icon, icon);
                RawImage ri = io.GetComponent<RawImage>();
                ri.texture = atlas; ri.uvRect = ChatIconUv; ri.raycastTarget = false;
            }
            Text t = UISharedFoundation.CreateText(go.transform, "Label", TitleCase(label), UITextRole.Body, TextAnchor.MiddleLeft, new Color(0.95f, 0.90f, 0.79f), true, new Vector2(100f, RailLabelHeight));
            t.font = CinzelRegular(); t.fontSize = 22; t.fontStyle = FontStyle.Normal;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 22;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(t);
            PlacePx(t.rectTransform, 82f, cy - RailLabelHeight * 0.5f, 104f, RailLabelHeight);
            GameObject dot = new GameObject("UnreadDot", typeof(RectTransform), typeof(Image));
            dot.transform.SetParent(go.transform, false);
            PlacePx(dot.GetComponent<RectTransform>(), 22f + icon - 14f, cy - icon * 0.5f - 2f, 20f, 20f);
            Image di = dot.GetComponent<Image>(); di.sprite = CircleSprite(); di.color = new Color(0.86f, 0.14f, 0.14f, 1f); di.raycastTarget = false;
            dot.SetActive(false);
            return dot;
        }

        /// <summary>The approved bronze octagon frame (the secondary 9-slice button art the Quests/Activities hub cards use) on a decorative Image.
        /// If that art is missing the Image is left transparent with a bronze outline: frame only, never a solid black box.</summary>
        public static void ApplyBronzeFrame(Image img)
        {
            Sprite frame = Resources.Load<Sprite>("UI/SharedFoundation/ui_button_secondary_normal_v1");
            if (frame != null)
            {
                img.sprite = frame;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
                UISharedFoundation.FitSlicedBorderToRect(img);
            }
            else
            {
                img.color = new Color(1f, 1f, 1f, 0f);
                img.gameObject.AddComponent<Outline>().effectColor = new Color(0.72f, 0.58f, 0.3f, 0.85f);
            }
        }

        public static Button AddHit(Transform parent, Control c, UnityAction action)
        {
            GameObject go = new GameObject(c.Name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), c.Src);
            RectTransform hitRect = go.GetComponent<RectTransform>();
            Rect hit = HitRectForTests(c);
            if (hit != ToCanvas(c.Src)) PlacePx(hitRect, hit.x, hit.y, hit.width, hit.height);
            Image img = go.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.004f);
            img.raycastTarget = true;
            Button b = go.GetComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            if (action != null) b.onClick.AddListener(action);
            return b;
        }

        public static Rect HitRectForTests(Control c)
        {
            Rect canvas = ToCanvas(c.Src);
            if (c.Name == Shop.Name) return new Rect(canvas.x, canvas.y, canvas.width, 112f); // 4 px before Chat.
            if (c.Name == Menu.Name) return new Rect(canvas.center.x - 63f, canvas.y, 126f, 126f); // preserve top, grow downward.
            return canvas;
        }

        /// <summary>Draws the kept parts of the baked artwork (HUD strip, left rail, Events badge) as clipped, non-raycast
        /// decoration over the clean backdrop, so the retired tile row / chat area baked into the artwork never shows.</summary>
        public static void AddKeptArtStrips(Transform parent)
        {
            Sprite art = Resources.Load<Sprite>(ArtResource);
            if (art == null) return;
            for (int i = 0; i < KeptArtRegions.Length; i++)
            {
                Rect r = KeptArtRegions[i];
                bool round = i == KeptArtRegions.Length - 1;
                GameObject holder = round
                    ? new GameObject("HomeArtStrip_" + i, typeof(RectTransform), typeof(Image), typeof(Mask))
                    : new GameObject("HomeArtStrip_" + i, typeof(RectTransform), typeof(RectMask2D));
                holder.transform.SetParent(parent, false);
                Place(holder.GetComponent<RectTransform>(), r);
                if (round)
                {
                    Image maskImg = holder.GetComponent<Image>();
                    maskImg.sprite = CircleSprite();
                    maskImg.raycastTarget = false;
                    holder.GetComponent<Mask>().showMaskGraphic = false;
                }

                GameObject img = new GameObject("Art", typeof(RectTransform), typeof(Image));
                img.transform.SetParent(holder.transform, false);
                RectTransform rt = img.GetComponent<RectTransform>();
                // The full artwork, positioned so artwork pixel (x,y) lands on the same canvas point as everywhere else.
                rt.anchorMin = new Vector2(-r.xMin / r.width, (r.yMax - SrcH) / r.height);
                rt.anchorMax = new Vector2((SrcW - r.xMin) / r.width, r.yMax / r.height);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                Image image = img.GetComponent<Image>();
                image.sprite = art;
                image.preserveAspect = false;
                image.raycastTarget = false;

                // The HUD band and rail are the approved dark chrome. Over the daylight Package 113 shell their hard
                // edges would read as a tone seam, so the band's dusk scenery is dimmed to the same dark HUD tone and
                // both edges get a soft shadow falloff. Same approved art, no new navigation; all non-raycast.
                if (i == 1) AddSeamTreatment(parent);
            }
        }

        private static Sprite _fadeVertical, _fadeHorizontal;

        private static Sprite FadeSprite(bool vertical)
        {
            ref Sprite cache = ref (vertical ? ref _fadeVertical : ref _fadeHorizontal);
            if (cache != null) return cache;
            const int N = 32;
            var tex = new Texture2D(vertical ? 1 : N, vertical ? N : 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int k = 0; k < N; k++)
            {
                float a = vertical ? k / (N - 1f) : 1f - k / (N - 1f); // vertical: top (high y) opaque; horizontal: left opaque
                tex.SetPixel(vertical ? 0 : k, vertical ? k : 0, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            cache = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            return cache;
        }

        private static void AddSeamLayer(Transform parent, string name, Rect src, Sprite sprite, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), src);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
        }

        private static void AddSeamTreatment(Transform parent)
        {
            Color hud = new Color(0.07f, 0.09f, 0.12f, 0.92f);
            Color shadow = new Color(0.02f, 0.03f, 0.05f, 0.6f);
            AddSeamLayer(parent, "HomeSeam_HudDim", new Rect(180f, 0f, SrcW - 180f, 200f), null, hud);
            AddSeamLayer(parent, "HomeSeam_HudShadow", new Rect(180f, 200f, SrcW - 180f, 60f), FadeSprite(true), shadow);
            AddSeamLayer(parent, "HomeSeam_RailShadow", new Rect(180f, 200f, 60f, SrcH - 200f), FadeSprite(false), shadow);
        }

        public static void AddCovers(Transform parent)
        {
            Texture2D art = Resources.Load<Texture2D>(ArtResource);
            foreach (Cover c in Covers)
            {
                if ((c.CloneDx != 0f || c.CloneDy != 0f) && art != null)
                {
                    GameObject cg = new GameObject(c.Name, typeof(RectTransform), typeof(RawImage));
                    cg.transform.SetParent(parent, false);
                    Place(cg.GetComponent<RectTransform>(), c.Src);
                    RawImage raw = cg.GetComponent<RawImage>();
                    raw.texture = art;
                    raw.uvRect = new Rect((c.Src.x + c.CloneDx) / SrcW, 1f - (c.Src.y + c.CloneDy + c.Src.height) / SrcH, c.Src.width / SrcW, c.Src.height / SrcH);
                    raw.raycastTarget = false;
                    continue;
                }

                GameObject go = new GameObject(c.Name, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
                Place(go.GetComponent<RectTransform>(), c.Src);
                Image img = go.GetComponent<Image>();
                if (c.Circle) img.sprite = CircleSprite();
                img.color = c.Fill;
                img.raycastTarget = false;
            }
        }

        private static Sprite _circle;

        /// <summary>A plain anti-aliased white disc (procedural mask for the round badge covers - not artwork).</summary>
        private static Sprite CircleSprite()
        {
            if (_circle != null) return _circle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "HomeBadgeCoverDisc" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    float a = Mathf.Clamp01(n * 0.5f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }

        /// <summary>Fits a value to its baked art slot on ONE line: the font shrinks from <paramref name="maxSize"/> down to the readable
        /// floor (never below it) when the string is wider than the slot, so a value like "100/100" cannot spill over the neighbouring
        /// pill's hit region. The slot, the baked art and the hit regions are not changed.</summary>
        public static void FitValueToSlot(Text t, Rect src, int maxSize, int floor)
        {
            if (t == null) return;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.fontSize = maxSize;
            float slotWidth = src.width * 1920f / SrcW;
            float preferred = t.preferredWidth;
            if (preferred > slotWidth)
                t.fontSize = Mathf.Max(floor, Mathf.FloorToInt(maxSize * slotWidth / preferred));
        }

        public const int HudValueFontSize = 30;
        public const int HudValueFontFloor = 22;

        // ---- Identity patches: the baked "Dragonlord" / "House Veylorn" text is covered by a texture painted from home_v2's OWN sky pixels at exactly the text rect
        // (8x2 grid of medians of each cell's darker 60 percent, text pixels excluded; bilinear) - no clone from elsewhere, so no seam or plate.
        public static readonly Rect NamePatch = new Rect(198f, 30f, 208f, 30f);
        public static readonly Rect HousePatch = new Rect(232f, 72f, 160f, 28f);
        private static readonly byte[] NamePatchCells =
        {
            12, 18, 23, 11, 17, 23, 12, 19, 24, 13, 20, 26, 15, 22, 28, 17, 24, 31, 19, 27, 33, 22, 30, 36,
            13, 19, 23, 16, 22, 28, 16, 23, 29, 19, 26, 31, 25, 32, 38, 27, 34, 40, 32, 39, 45, 36, 43, 49,
        };
        private static readonly byte[] HousePatchCells =
        {
            18, 26, 33, 20, 27, 34, 23, 31, 39, 29, 36, 44, 32, 40, 48, 36, 44, 52, 40, 48, 56, 45, 53, 61,
            24, 31, 39, 28, 37, 44, 34, 43, 50, 40, 49, 57, 44, 53, 61, 44, 57, 65, 51, 62, 68, 56, 66, 74,
        };

        private static void AddTexturePatch(Transform parent, string name, Rect art, byte[] cells, int cols, int rows)
        {
            var tex = new Texture2D(cols, rows, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = name };
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    int i = (y * cols + x) * 3;
                    tex.SetPixel(x, rows - 1 - y, new Color32(cells[i], cells[i + 1], cells[i + 2], 255));
                }
            tex.Apply();
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), art);
            RawImage raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
        }

        public static void AddIdentityPatches(Transform parent)
        {
            AddTexturePatch(parent, "Cover_NamePatch", NamePatch, NamePatchCells, 8, 2);
            AddTexturePatch(parent, "Cover_HousePatch", HousePatch, HousePatchCells, 8, 2);
        }

        // ---- Events timer plate. The baked "2D 18H" in the approved art is a mock value, so ONLY its text is covered, by a plate painted from the pill's own
        // interior (median of the pill's dark pixels in home_v2, 6x3 cells, bilinear): no clone of sky or nearby art. The pill border and the EVENTS medallion
        // and label stay untouched. The runtime countdown is drawn on the plate only when a banner source reports an active event.
        /// <summary>Plate rect in artwork pixels: inside the pill's border (pill outer ~1526-1632 x 256-290).</summary>
        public static readonly Rect EventsTimerPlate = new Rect(1535f, 261f, 87f, 25f);
        private static readonly byte[] EventsTimerPlateCells =   // 3 rows x 6 cols x RGB, from home_v2.png
        {
            19,21,17, 10,15,12, 8,15,13, 9,12,11, 7,9,9, 7,10,11,
            12,16,13, 8,14,10, 6,10,9, 4,8,6, 7,8,6, 7,11,12,
            8,13,11, 6,10,8, 7,13,10, 7,12,10, 5,9,9, 6,10,11,
        };
        public const string EventsTimerTextName = "EventsTimerText";

        /// <summary>Builds the plate and an empty countdown text on it; returns the text (empty = no digits shown).</summary>
        public static Text AddEventsTimerPlate(Transform parent)
        {
            var tex = new Texture2D(6, 3, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "HomeEventsTimerPlate" };
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 6; x++)
                {
                    int i = (y * 6 + x) * 3;
                    tex.SetPixel(x, 2 - y, new Color32(EventsTimerPlateCells[i], EventsTimerPlateCells[i + 1], EventsTimerPlateCells[i + 2], 255));
                }
            tex.Apply();
            GameObject go = new GameObject("Cover_EventsTimerPlate", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            Place(go.GetComponent<RectTransform>(), EventsTimerPlate);
            RawImage raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            Text t = AddText(parent, EventsTimerTextName, EventsTimerPlate, string.Empty, TextAnchor.MiddleCenter, new Color(0.96f, 0.86f, 0.62f), 20, false);
            t.font = CinzelRegular();
            return t;
        }

        public static Text AddText(Transform parent, string name, Rect src, string value, TextAnchor anchor, Color color, int size, bool bold = true)
        {
            Text t = UISharedFoundation.CreateText(parent, name, value, UITextRole.Body, anchor, color, false, new Vector2(120f, 30f));
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.raycastTarget = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            UISharedFoundation.ApplyTextShadow(t);
            Place(t.rectTransform, src);
            return t;
        }
    }

    /// <summary>Home's four runtime tiles (STORY, CARDS, EMPIRE, ACTIVITIES), in 1920x1080 canvas pixels (top-left origin). They sit exactly over the
    /// artwork's baked tile row (art rects mapped to the canvas) and are opaque, so no baked tile art or label (STORY / CARDS / SHOP / BATTLE) shows
    /// through. Clear of the left rail (x &lt; 207) and the HUD hit areas (y &lt; 221).</summary>
    public static class HomePrimaryLayout
    {
        public const string Container = "HomePrimaryPillars";
        // Retired runtime buttons (Shop moved to the rail, Collection is the CARDS tile, Social is the chat bar). The names stay declared so existing
        // references keep compiling; nothing builds them any more.
        public const string ShopButton = "Btn_Shop";
        public const string CollectionButton = "Btn_Collection";
        public const string SocialButton = "Btn_Social";
        public static readonly string[] SecondaryNames = { ShopButton, CollectionButton, SocialButton };

        public static readonly string[] PillarNames =
        {
            "Pillar_0_STORY", "Pillar_1_CARDS", "Pillar_2_EMPIRE", "Pillar_3_ACTIVITIES",
        };
        public static readonly string[] PillarLabels = { "STORY", "CARDS", "EMPIRE", "VANGUARD" }; // D64: Pillar_3_ACTIVITIES stays the route/object name

        // The baked tiles in artwork pixels (outer frame plus the round medallion above each): x starts 170/520/870/1220, 348 wide, y 592..914.
        private static Rect FromArt(float x) => HomeArtBoundLayout.ToCanvas(new Rect(x, 592f, 348f, 322f));
        public static readonly Rect[] PillarRects =
        {
            FromArt(170f), FromArt(520f), FromArt(870f), FromArt(1220f),
        };

        /// <summary>The compact chat bar: lower-left, above the STORY tile and clear of the left rail (x &lt; 207), clipped to its own rect.</summary>
        public static readonly Rect ChatBarRect = new Rect(224f, 366f, 480f, 306f); // MS-47: wider (clear of the Shop rect at x 722) and taller for three two-line messages; // owner 2026-10-11: ~420 wide, left of the castle tower: shell strip 88 (uniformly scaled 634x133) + 4 gap + 3 lines x 28 + 4 + 30 footer; bottom stays y 672

        public static readonly Rect ShopRect = new Rect(722f, 440f, 470f, 96f);
        public static readonly Rect CollectionRect = new Rect(1228f, 440f, 470f, 96f);
        public static readonly Rect SocialRect = new Rect(722f, 554f, 470f, 96f);
        public static readonly Rect[] SecondaryRects = { ShopRect, CollectionRect, SocialRect };
    }
}
