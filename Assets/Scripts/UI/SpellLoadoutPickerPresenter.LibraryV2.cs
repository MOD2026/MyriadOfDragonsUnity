using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Metagame;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-211 (5): the Spell Library laid out as the approved UX86_SpellLibraryV2 mock: Loadout panel (slot rows) on the left, filter chips + search / sort + a six-column spell grid
    /// in the centre, the selected spell's detail and Equip / Replace / Remove on the right. The logic (equip, replace, remove, filters, locks) is the existing presenter logic; this file is the visual layer
    /// that replaces the dais / plinth scene of Library3D.</summary>
    public partial class SpellLoadoutPickerPresenter
    {
        // CR-587: the Spell Library rebuilt on the SpellLibrary3DV1 pieces (root-level SL_* bodies + Crowns/) at the mock's 1920x1080 layout. A panel or the title plaque is its body plus ITS OWN crown drawn on top
        // (never the body alone); the crown is centred on the body at the offset SpellLibrary_layout.json gives (crown_y_in_body), at native size. Bodies carry no imported 9-slice borders, so they are sliced
        // at runtime with the layout file's nine_slice_estimate. The icons are the existing spell objects (SpellObjects3DV1), the numbers and effect text come from the spell data.
        private const int V2Cols = 3, V2Rows = 2, V2PerPage = V2Cols * V2Rows;
        private const string SlRoot = "UI/SpellLibrary3DV1/", SlCrowns = "UI/SpellLibrary3DV1/Crowns/";
        private static readonly Color V2Gold = new Color(0.96f, 0.80f, 0.42f), V2Ivory = new Color(0.96f, 0.92f, 0.82f), V2Dim = new Color(0.78f, 0.76f, 0.70f);

        private bool _v2;
        private bool _v2OwnedOnly = true;
        private int _v2Page;
        private Text _v2Counter, _v2PageText;
        private readonly Image[] _v2TileFrame = new Image[V2PerPage], _v2TileObj = new Image[V2PerPage], _v2TileLock = new Image[V2PerPage];
        private readonly Text[] _v2TileName = new Text[V2PerPage];
        private readonly Image[] _v2SlotFrame = new Image[6], _v2SlotObj = new Image[6], _v2SlotLock = new Image[6];
        private readonly Text[] _v2SlotName = new Text[6], _v2SlotKind = new Text[6];
        private readonly Image[] _v2SlotSel = new Image[6];
        private readonly List<Image> _v2Chips = new List<Image>();
        private Image _v2OwnedPill, _v2AllPill, _v2DetailObj, _v2StatusPlate;
        private Text _v2Name, _v2Cooldown, _v2Desc, _v2StatA, _v2StatB, _v2StatC, _v2Sort;

        private static readonly Dictionary<string, Sprite> SlSliced = new Dictionary<string, Sprite>();

        /// <summary>A SpellLibrary3DV1 body re-created with 9-slice borders (left, top, right, bottom in sprite px); cached. Null (with a warning) when the piece is missing.</summary>
        private static Sprite SlBody(string piece, int l, int t, int r, int b)
        {
            if (SlSliced.TryGetValue(piece, out Sprite hit) && hit != null) return hit;
            Sprite src = Resources.Load<Sprite>(SlRoot + piece);
            if (src == null) { Debug.LogWarning("[SpellLibrary3DV1] Missing sprite '" + piece + "'."); return null; }
            Sprite sl = Sprite.Create(src.texture, src.rect, new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(l, b, r, t));
            sl.name = piece + "_sliced";
            SlSliced[piece] = sl;
            return sl;
        }

        private static Sprite SlSmall(string piece) => SlBody(piece, 30, 24, 30, 20);
        private static Sprite SlRow(string piece) => SlBody(piece, 24, 24, 24, 24);
        private static Sprite SlFrame(string piece) => SlBody(piece, 30, 30, 30, 30);

        /// <summary>An image at a canvas px rect (top-left origin), drawn sliced when it carries borders and never aspect-locked.</summary>
        private Image SlImage(Transform parent, string name, Sprite sp, float x, float y, float w, float h, bool raycast = false)
        {
            Image img = L3Image(parent, name, sp, x, y, w, h, raycast);
            img.preserveAspect = false;
            img.type = sp != null && sp.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            if (img.type == Image.Type.Sliced && sp != null)
                img.pixelsPerUnitMultiplier = Mathf.Max(1f, sp.rect.width / Mathf.Max(1f, w), sp.rect.height / Mathf.Max(1f, h));
            return img;
        }

        /// <summary>The panel's own crown at native size, centred on the body, its top at <paramref name="crownYInBody"/> (layout file) from the body's top; drawn last so it sits on the body, never under it.</summary>
        private void SlCrown(Transform root, string name, string crownPiece, float bodyX, float bodyY, float bodyW, float crownYInBody)
        {
            Sprite c = Resources.Load<Sprite>(SlCrowns + crownPiece);
            if (c == null) { Debug.LogWarning("[SpellLibrary3DV1] Missing crown '" + crownPiece + "'."); return; }
            Image img = L3Image(root, name, c, bodyX + bodyW * 0.5f - c.rect.width * 0.5f, bodyY + crownYInBody, c.rect.width, c.rect.height);
            img.preserveAspect = false; img.raycastTarget = false;
        }

        private static Text V2Txt(Transform p, string name, string text, float x, float y, float w, float h, int size, Color col, bool bold, TextAnchor a = TextAnchor.MiddleLeft)
        {
            Text t = Guild3D.Label(p, name, text, x, y, w, h, size, col, bold, a);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = Mathf.Max(18, size);      // 18 px floor, wrap on, best-fit inside its plate
            return t;
        }

        /// <summary>P2385: the label of a locked row: the requirement that opens it (research FD-01, Avatar level 10, Avatar level 20), in that order for the locked rows.</summary>
        private string LockedSlotText(int slotIndex)
        {
            List<string> unmet = SpellLoadoutAutoEquip.UnmetSlotRequirements(_slotAvatarLevel, _slotFormationDoctrine);
            int k = slotIndex - _requiredSlots; string requirement = k >= 0 && k < unmet.Count ? unmet[k] : string.Empty;
            if (requirement == SpellLoadoutAutoEquip.FormationDoctrineNodeId) return StringTable.F("spellloadoutpickerpresenter_libraryv2.slot_locked_research", "Spell Slot {0} - Research FD-01 in the Academy", slotIndex + 1);
            return StringTable.F("spellloadoutpickerpresenter_libraryv2.slot_locked", "Spell Slot {0} - Unlocks at Avatar Level {1}", slotIndex + 1, requirement);
        }

        private void BuildLibraryV2()
        {
            if (_canvasObj == null || _l3Frame != null) return;
            Transform canvas = _canvasObj.transform;
            Transform oldBg = canvas.Find("Background");
            if (oldBg != null) { Image oi = oldBg.GetComponent<Image>(); if (oi != null) { oi.preserveAspect = false; oi.color = new Color(0.55f, 0.55f, 0.62f, 1f); } }      // the ONE backdrop: the shared 3D Cards backdrop bound by SpellLoadoutUiLibrary.LoadShell; no second copy is drawn above it

            var frameGo = new GameObject("SpellLibrary3D", typeof(RectTransform));
            frameGo.transform.SetParent(canvas, false);
            _l3Frame = (RectTransform)frameGo.transform;
            _l3Frame.anchorMin = _l3Frame.anchorMax = new Vector2(0.5f, 0.5f); _l3Frame.pivot = new Vector2(0.5f, 0.5f);
            _l3Frame.sizeDelta = new Vector2(1920f, 1080f); _l3Frame.anchoredPosition = Vector2.zero;
            _l3Frame.SetSiblingIndex((oldBg != null ? oldBg.GetSiblingIndex() : 0) + 1);
            Transform root = _l3Frame;
            _v2 = true;

            // ---- Back (the shared button, dressed as SL_Back) and the title plaque
            Transform backT = canvas.Find("LoadoutHeader/Btn_Back");
            if (backT != null)
            {
                Image bi = backT.GetComponent<Image>();
                Sprite bs = Resources.Load<Sprite>(SlRoot + "SL_Back");
                if (bi != null && bs != null)
                {
                    bi.sprite = bs; bi.type = Image.Type.Simple; bi.preserveAspect = false; bi.color = Color.white; bi.raycastTarget = true;
                    foreach (Graphic g in backT.GetComponentsInChildren<Graphic>(true)) if (g != bi) g.enabled = false;      // its own label / glyph: the piece carries the arrow
                    Guild3D.PlaceTopLeft((RectTransform)backT, 48f, 32f, 160f, 96f);      // CR-603: the shared Back rect
                }
            }
            const float plaqueX = 520f, plaqueY = 30f, plaqueW = 880f, plaqueH = 96f;
            SlImage(root, "TitlePlaque", SlBody("SL_Title_Plaque_Body", 80, 30, 80, 30), plaqueX, plaqueY, plaqueW, plaqueH);
            V2Txt(root, "Title", StringTable.T("spellloadoutpickerpresenter_libraryv2.spell_library", "SPELL LIBRARY"), 700f, plaqueY + 8f, 520f, 80f, 56, V2Gold, true, TextAnchor.MiddleCenter);

            // ---- LOADOUT panel (x 165-605, y 145-985)
            const float lpX = 165f, lpY = 145f, lpW = 440f, lpH = 840f;
            SlImage(root, "LoadoutPanel", SlBody("SL_Panel_Loadout_Body", 45, 40, 45, 40), lpX, lpY, lpW, lpH);
            _v2Counter = V2Txt(root, "LoadoutTitle", string.Empty, lpX + 60f, 190f, lpW - 120f, 48f, 32, V2Gold, true, TextAnchor.MiddleCenter);
            SlImage(root, "LoadoutRule", SlSmall("SL_StatRow_Body"), lpX + 60f, lpY + 80f, lpW - 120f, 24f);
            const float rowX = 188f, rowW = 397f, rowH = 96f, rowPitch = 108f, rowY0 = 252f;
            for (int s = 0; s < SpellLoadoutAutoEquip.MaxSlotCount; s++)      // P2317d (AD-79): four rows at every level, no fifth or sixth
            {
                float y = rowY0 + s * rowPitch;
                bool open = s < _requiredSlots;
                Image row = SlImage(root, "SlotRow_" + s, SlRow("SL_Row_Empty"), rowX, y, rowW, rowH, open);
                _v2SlotSel[s] = row;
                _v2SlotFrame[s] = SlImage(row.transform, "Frame", SlFrame("SL_Icon_Frame_Body"), 8f, 8f, 80f, 80f);
                _v2SlotObj[s] = L3Image(row.transform, "Obj", null, 16f, 14f, 64f, 66f);
                _v2SlotLock[s] = L3Image(row.transform, "Lock", L3Padlock(), 26f, 22f, 44f, 52f);
                _v2SlotName[s] = V2Txt(row.transform, "Name", string.Empty, 100f, 6f, rowW - 112f, 46f, 32, V2Ivory, true);
                _v2SlotKind[s] = V2Txt(row.transform, "Kind", string.Empty, 100f, 52f, rowW - 112f, 38f, 22, V2Dim, false);
                _v2SlotName[s].resizeTextForBestFit = true; _v2SlotName[s].resizeTextMinSize = 18; _v2SlotName[s].resizeTextMaxSize = 28; _v2SlotName[s].horizontalOverflow = HorizontalWrapMode.Overflow; _v2SlotName[s].verticalOverflow = VerticalWrapMode.Overflow;
                _v2SlotKind[s].resizeTextForBestFit = true; _v2SlotKind[s].resizeTextMinSize = 18; _v2SlotKind[s].resizeTextMaxSize = 22; _v2SlotKind[s].horizontalOverflow = HorizontalWrapMode.Overflow; _v2SlotKind[s].verticalOverflow = VerticalWrapMode.Overflow;
                if (open) { int slot = s; L3Button(row, () => SelectSlot(slot)); }
                else
                {
                    // a locked row carries "Spell Slot N - Unlocks at Avatar Level 10" in a taller, wrapping name box (its kind line stays empty)
                    Guild3D.PlaceTopLeft(_v2SlotName[s].rectTransform, 100f, 6f, rowW - 112f, 84f);
                    _v2SlotName[s].horizontalOverflow = HorizontalWrapMode.Wrap; _v2SlotName[s].verticalOverflow = VerticalWrapMode.Overflow;
                }
            }

            // ---- CENTRE panel (x 617-1237): tabs, search + sort, the tile grid, Owned / All, paging
            const float cpX = 617f, cpY = 145f, cpW = 620f, cpH = 840f;
            SlImage(root, "CentrePanel", SlBody("SL_Panel_Centre_Body", 40, 50, 40, 40), cpX, cpY, cpW, cpH);
            _v2Chips.Clear();
            string[] chipLabel = { "ALL", "DMG", "HEAL", "BUFF", "CTRL", "UTIL" };
            float[] tabX = { 632f, 732f, 832f, 932f, 1032f, 1132f }, tabW = { 95f, 95f, 95f, 95f, 95f, 95f };
            for (int i = 0; i < chipLabel.Length; i++)
            {
                Image chip = SlImage(root, "Filter_" + chipLabel[i], SlSmall("SL_Tab_Normal_Body"), tabX[i], 188f, tabW[i], 50f, true);      // CR-1282: 16 px lower and 6 px shorter: the centre crest ornament cut the HEAL / BUFF / CTRL tabs
                int captured = i;
                L3Button(chip, () => { _l3Filter = captured; _v2Page = 0; RefreshLibrary3D(); });
                Text chipText = V2Txt(chip.transform, "Text", chipLabel[i], 10f, 12f, tabW[i] - 20f, 34f, 20, V2Ivory, true, TextAnchor.MiddleCenter);      // CR-1513 (P1513 item 2): 8 px lower and 34 high: the tab plate's raised top ornament cut the glyph tops
                chipText.resizeTextForBestFit = true; chipText.resizeTextMinSize = 18; chipText.resizeTextMaxSize = 20; chipText.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 18;      // CR-669: 95 px tabs: HEAL / UTIL touched the plate ends at 22
                _v2Chips.Add(chip);
            }
            Image searchImg = SlImage(root, "Pill_Search", SlBody("SL_Search", 28, 26, 28, 26), 636f, 250f, 280f, 56f, true);
            _l3Search = V2Txt(searchImg.transform, "Text", StringTable.T("spellloadoutpickerpresenter_libraryv2.search_spells", "Search"), 58f, 4f, 220f, 48f, 24, V2Ivory, false, TextAnchor.MiddleLeft);
            // the search pill IS the input field: one object draws and takes the tap
            _l3SearchInput = searchImg.gameObject.AddComponent<InputField>();
            _l3SearchInput.targetGraphic = searchImg; _l3SearchInput.transition = Selectable.Transition.None; searchImg.raycastTarget = true;
            var inputText = new GameObject("SearchInputText", typeof(RectTransform), typeof(Text)); inputText.transform.SetParent(searchImg.transform, false);
            inputText.GetComponent<Text>().raycastTarget = false;
            _l3SearchInput.textComponent = inputText.GetComponent<Text>();
            _l3SearchInput.textComponent.font = HomeArtBoundLayout.CinzelBold(); _l3SearchInput.textComponent.enabled = false;
            _l3SearchInput.onValueChanged.AddListener(_ => { _v2Page = 0; RefreshLibrary3D(); });
            Image sortImg = SlImage(root, "Pill_Sort", SlBody("SL_Sort", 28, 26, 28, 26), 920f, 250f, 280f, 56f, true);
            _v2Sort = V2Txt(sortImg.transform, "Text", string.Empty, 14f, 4f, 206f, 48f, 24, V2Ivory, true, TextAnchor.MiddleCenter);
            _v2Sort.resizeTextForBestFit = true; _v2Sort.resizeTextMinSize = 18; _v2Sort.resizeTextMaxSize = 19; _v2Sort.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 18;      // CR-669: "SORT BY DEFAULT" filled the whole 280 px pill
            L3Button(sortImg, () => { _l3SortMode = (_l3SortMode + 1) % 4; _v2Page = 0; RefreshLibrary3D(); });

            const float tileW = 172f, tileH = 210f, tilePitchX = 194f, tilePitchY = 228f, tileX0 = 655f, tileY0 = 336f;
            for (int i = 0; i < V2PerPage; i++)
            {
                int col = i % V2Cols, row = i / V2Cols;
                float x = tileX0 + col * tilePitchX, y = tileY0 + row * tilePitchY;
                _v2TileFrame[i] = SlImage(root, "Tile_" + i, SlFrame("SL_Tile_Normal_Body"), x, y, tileW, tileH, true);
                int idx = i;
                L3Button(_v2TileFrame[i], () => V2FocusTile(idx));
                _v2TileObj[i] = L3Image(_v2TileFrame[i].transform, "Obj", null, 12f, 12f, tileW - 24f, 140f);
                SlImage(_v2TileFrame[i].transform, "NamePlate", SlSmall("SL_StatRow_Body"), 6f, 148f, tileW - 12f, 40f, true);      // CR-1282: 12 px higher: the name stood on the tile frame's bottom border
                _v2TileLock[i] = L3Image(_v2TileFrame[i].transform, "Lock", L3Padlock(), tileW * 0.5f - 22f, 62f, 44f, 52f);
                _v2TileName[i] = V2Txt(_v2TileFrame[i].transform, "Name", string.Empty, 10f, 148f, tileW - 20f, 40f, 22, V2Ivory, true, TextAnchor.MiddleCenter);
                _v2TileName[i].resizeTextForBestFit = true; _v2TileName[i].resizeTextMinSize = 18; _v2TileName[i].resizeTextMaxSize = 20; _v2TileName[i].gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 18;      // CR-669 (P669): tour44b: FIRESTORM / DIVINE BOLT / CINDER LASH ran past the 172 px tile at 22-24; fit to 18 (the skin must not lift it back) _v2TileName[i].horizontalOverflow = HorizontalWrapMode.Overflow; _v2TileName[i].verticalOverflow = VerticalWrapMode.Overflow;
                UISharedFoundation.ApplyTextShadow(_v2TileName[i]);
            }

            _v2OwnedPill = SlImage(root, "Pill_Owned", SlSmall("SL_Tab_Normal_Body"), 650f, 893f, 142f, 62f, true);
            V2Txt(_v2OwnedPill.transform, "Text", StringTable.T("spellloadoutpickerpresenter_libraryv2.owned", "Owned"), 10f, 6f, 122f, 48f, 24, V2Ivory, true, TextAnchor.MiddleCenter);
            L3Button(_v2OwnedPill, () => { _v2OwnedOnly = true; _v2Page = 0; RefreshLibrary3D(); });
            _v2AllPill = SlImage(root, "Pill_All", SlSmall("SL_Tab_Normal_Body"), 798f, 893f, 130f, 62f, true);
            V2Txt(_v2AllPill.transform, "Text", StringTable.T("spellloadoutpickerpresenter_libraryv2.all", "All"), 10f, 6f, 110f, 48f, 24, V2Ivory, true, TextAnchor.MiddleCenter);
            L3Button(_v2AllPill, () => { _v2OwnedOnly = false; _v2Page = 0; RefreshLibrary3D(); });

            Sprite al = Resources.Load<Sprite>(SlRoot + "SL_Arrow_Left"), ar = Resources.Load<Sprite>(SlRoot + "SL_Arrow_Right");
            L3Button(L3Image(root, "Arrow_Left", al, 966f, 893f, 62f, 62f, true), () => { _v2Page = Mathf.Max(0, _v2Page - 1); RefreshLibrary3D(); });
            SlImage(root, "PagePlate", SlRow("SL_Row_Empty"), 1034f, 897f, 106f, 54f);
            _v2PageText = V2Txt(root, "PageText", "1/1", 1040f, 899f, 94f, 50f, 26, V2Ivory, true, TextAnchor.MiddleCenter);
            L3Button(L3Image(root, "Arrow_Right", ar, 1146f, 893f, 62f, 62f, true), () => { _v2Page++; RefreshLibrary3D(); });

            // ---- DETAIL panel (x 1250-1882)
            const float dpX = 1250f, dpY = 145f, dpW = 632f, dpH = 840f;
            SlImage(root, "DetailPanel", SlBody("SL_Panel_Detail_Body", 45, 40, 45, 40), dpX, dpY, dpW, dpH);
            SlImage(root, "DetailIconFrame", SlFrame("SL_Icon_Frame_Body"), 1288f, 186f, 226f, 240f);
            _v2DetailObj = L3Image(root, "DetailObject", null, 1304f, 202f, 194f, 208f);
            _v2Name = V2Txt(root, "DetailName", string.Empty, 1536f, 190f, 272f, 76f, 40, V2Gold, true, TextAnchor.MiddleCenter);
            _v2Name.resizeTextForBestFit = true; _v2Name.resizeTextMinSize = 22; _v2Name.resizeTextMaxSize = 40; _v2Name.horizontalOverflow = HorizontalWrapMode.Overflow; _v2Name.verticalOverflow = VerticalWrapMode.Overflow;
            SlImage(root, "DetailRule", SlSmall("SL_StatRow_Body"), 1540f, 268f, 312f, 22f);
            SlImage(root, "CooldownSecondsRow", SlRow("SL_Row_Empty"), 1536f, 296f, 320f, 58f);
            V2Txt(root, "CooldownSecondsLabel", StringTable.T("spellloadoutpickerpresenter_libraryv2.cooldown_seconds_label", "Cooldown"), 1556f, 298f, 200f, 54f, 28, V2Ivory, false);
            _v2Cooldown = V2Txt(root, "DetailCooldownSeconds", string.Empty, 1766f, 298f, 76f, 54f, 30, V2Gold, true, TextAnchor.MiddleRight);
            Image dupRow = SlImage(root, "CooldownRow", SlRow("SL_Row_Empty"), 1536f, 364f, 320f, 58f);
            Text dupLabel = V2Txt(root, "CooldownLabel", StringTable.T("spellloadoutpickerpresenter_libraryv2.cooldown_label", "Cooldown"), 1556f, 366f, 200f, 54f, 28, V2Ivory, false);
            _v2StatB = V2Txt(root, "StatB", string.Empty, 1766f, 366f, 76f, 54f, 30, V2Gold, true, TextAnchor.MiddleRight);
            dupRow.gameObject.SetActive(false); dupLabel.gameObject.SetActive(false); _v2StatB.gameObject.SetActive(false);      // P2657: the details printed COOLDOWN twice (the same number in two rows): one row stays
            SlImage(root, "EffectBox", SlRow("SL_Row_Empty"), 1286f, 450f, 570f, 160f);
            _v2StatA = V2Txt(root, "StatA", string.Empty, 1312f, 456f, 520f, 46f, 34, V2Gold, true);
            _v2Desc = V2Txt(root, "DetailDesc", string.Empty, 1312f, 504f, 520f, 100f, 28, V2Ivory, false, TextAnchor.UpperLeft);
            _v2StatusPlate = SlImage(root, "UnlockedStatus", SlSmall("SL_Btn_Success_Body"), 1332f, 628f, 478f, 60f);
            _v2StatC = V2Txt(_v2StatusPlate.transform, "Text", string.Empty, 24f, 4f, 430f, 52f, 30, V2Ivory, true, TextAnchor.MiddleCenter);
            _l3Equip = V2Action(root, "Btn_Equip", "SL_Btn_Primary_Body", 1330f, 706f, StringTable.T("spellloadoutpickerpresenter_libraryv2.equip", "Equip"), EquipFocused);
            _l3Replace = V2Action(root, "Btn_Replace", "SL_Btn_Secondary_Body", 1330f, 792f, StringTable.T("spellloadoutpickerpresenter_libraryv2.replace", "Replace"), EquipFocused);
            _l3Remove = V2Action(root, "Btn_Remove", "SL_Btn_Danger_Body", 1330f, 878f, StringTable.T("spellloadoutpickerpresenter_libraryv2.remove", "Remove"), RemoveFocused);

            // ---- the crowns, last: each panel and the plaque wears its own (offsets from SpellLibrary_layout.json)
            SlCrown(root, "Crown_Plaque", "SL_Crown_Title_Plaque", plaqueX, plaqueY, plaqueW, -35f);
            SlCrown(root, "Crown_Loadout", "SL_Crown_Panel_Loadout", lpX, lpY, lpW, -32f);
            SlCrown(root, "Crown_Centre", "SL_Crown_Panel_Centre", cpX, cpY, cpW, -46f);
            SlCrown(root, "Crown_Detail", "SL_Crown_Panel_Detail", dpX, dpY, dpW, -32f);

            // the existing status line and the existing Confirm control keep their behaviour; they are placed and dressed here
            PlaceInFrame(canvas.Find("InfoLine"), new Vector4(620f, 990f, 614f, 56f));
            { Transform sl = canvas.Find("InfoLine/StatusLine"); if (sl != null) { var srt = (RectTransform)sl; srt.anchorMin = new Vector2(0.02f, 0f); srt.anchorMax = new Vector2(0.98f, 1f); srt.offsetMin = new Vector2(0f, 2f); srt.offsetMax = new Vector2(0f, -2f); } }
            PlaceInFrame(canvas.Find("ConfirmBar"), new Vector4(188f, 890f, 397f, 68f));
            {
                Transform cb = canvas.Find("ConfirmBar/Btn_ConfirmLoadout");
                Image ci = cb != null ? cb.GetComponent<Image>() : null;
                Sprite cs = SlSmall("SL_Btn_Primary_Body");
                if (ci != null && cs != null) { ci.sprite = cs; ci.type = Image.Type.Sliced; ci.preserveAspect = false; ci.color = Color.white; }
                Text ct = cb != null ? cb.GetComponentInChildren<Text>() : null;
                if (ct != null)
                {
                    var crt = ct.rectTransform; crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = new Vector2(30f, 8f); crt.offsetMax = new Vector2(-30f, -10f);
                    ct.horizontalOverflow = HorizontalWrapMode.Wrap; ct.verticalOverflow = VerticalWrapMode.Truncate; ct.resizeTextForBestFit = true; ct.resizeTextMinSize = 18; ct.resizeTextMaxSize = 30;
                }
            }
            foreach (string n in new[] { "InfoLine", "ConfirmBar" }) { Transform t = canvas.Find(n); if (t != null) t.SetAsLastSibling(); }
            Transform headerTop = canvas.Find("LoadoutHeader"); if (headerTop != null) headerTop.SetAsLastSibling();
            RefreshLibrary3D();
        }

        private Sprite L3Padlock() => _l3Padlock ?? (_l3Padlock = CropPadlock(L3Sprite("Socket_Locked_On_Plinth")));

        private Button V2Action(Transform root, string name, string piece, float x, float y, string label, UnityEngine.Events.UnityAction onClick)
        {
            Image img = SlImage(root, name, SlSmall(piece), x, y, 482f, 66f, true);
            Button b = L3Button(img, onClick);
            V2Txt(img.transform, "Label", label, 30f, 4f, 422f, 58f, 34, V2Ivory, true, TextAnchor.MiddleCenter);
            return b;
        }

        private List<AvatarSpell> V2Visible()
        {
            List<AvatarSpell> list = L3Visible();
            if (_v2OwnedOnly) list = list.Where(s => _ownedIds.Contains(s.Id)).ToList();
            return list;
        }

        private void V2FocusTile(int tile)
        {
            List<AvatarSpell> list = V2Visible();
            int i = _v2Page * V2PerPage + tile;
            if (i < 0 || i >= list.Count) return;
            AvatarSpell spell = list[i];
            _focusedSpellId = spell.Id;
            if (!_ownedIds.Contains(spell.Id)) SetStatus($"{spell.Name} is locked: {SpellUnlockResolver.UnlockRequirementLabel(spell)}.");
            RefreshLibrary3D();
        }

        private void RefreshLibraryV2()
        {
            for (int i = 0; i < _v2Chips.Count; i++) _v2Chips[i].sprite = SlSmall(i == _l3Filter ? "SL_Tab_Selected_Body" : "SL_Tab_Normal_Body");
            _v2OwnedPill.sprite = SlSmall(_v2OwnedOnly ? "SL_Tab_Selected_Body" : "SL_Tab_Normal_Body");
            _v2AllPill.sprite = SlSmall(_v2OwnedOnly ? "SL_Tab_Normal_Body" : "SL_Tab_Selected_Body");
            _l3Search.text = _l3SearchInput != null && !string.IsNullOrEmpty(_l3SearchInput.text) ? _l3SearchInput.text : StringTable.T("spellloadoutpickerpresenter_libraryv2.search_spells", "Search");
            _v2Sort.text = _l3SortMode == 1 ? StringTable.T("spellloadoutpickerpresenter_libraryv2.sort_name", "Sort by Name")
                : _l3SortMode == 2 ? StringTable.T("spellloadoutpickerpresenter_libraryv2.sort_power", "Sort by Power")
                : _l3SortMode == 3 ? StringTable.T("spellloadoutpickerpresenter_libraryv2.sort_cooldown", "Sort by Cooldown")
                : StringTable.T("spellloadoutpickerpresenter_libraryv2.sort_default", "Sort by Default");

            Transform infoPlate = _canvasObj.transform.Find("InfoLine/InfoPlate");
            if (infoPlate != null) infoPlate.gameObject.SetActive(_statusText != null && !string.IsNullOrEmpty(_statusText.text));      // the status plate shows only while it has something to say
            // the grid
            List<AvatarSpell> list = V2Visible();
            int pages = Mathf.Max(1, Mathf.CeilToInt(list.Count / (float)V2PerPage));
            _v2Page = Mathf.Clamp(_v2Page, 0, pages - 1);
            _v2PageText.text = StringTable.F("spellloadoutpickerpresenter_libraryv2.page", "{0}/{1}", _v2Page + 1, pages);
            for (int i = 0; i < V2PerPage; i++)
            {
                int idx = _v2Page * V2PerPage + i;
                bool has = idx < list.Count;
                _v2TileFrame[i].gameObject.SetActive(has);
                if (!has) continue;
                AvatarSpell spell = list[idx];
                bool owned = _ownedIds.Contains(spell.Id), focus = spell.Id == _focusedSpellId, equipped = SlotHolding(spell.Id) >= 0;
                bool lit = focus || equipped;
                _v2TileFrame[i].sprite = SlFrame(lit ? "SL_Tile_Selected_Body" : "SL_Tile_Normal_Body");
                _v2TileFrame[i].rectTransform.localScale = lit ? new Vector3(1.07f, 1.04f, 1f) : Vector3.one;      // the selected body carries its glow outside the plate: drawn a little larger
                _v2TileFrame[i].color = owned ? Color.white : new Color(0.62f, 0.62f, 0.66f, 1f);
                Sprite obj = L3Object(spell.Id);
                _v2TileObj[i].sprite = obj; _v2TileObj[i].enabled = obj != null; _v2TileObj[i].preserveAspect = true;
                _v2TileObj[i].color = owned ? Color.white : new Color(0.34f, 0.34f, 0.38f, 1f);
                _v2TileLock[i].enabled = !owned && _v2TileLock[i].sprite != null;
                _v2TileName[i].text = spell.Name;
            }

            // P2385: the loadout rows: filled = icon + name + "Category | Cooldown N s"; empty = "Equip a spell"; locked = padlock + "Locked"
            for (int s = 0; s < SpellLoadoutAutoEquip.MaxSlotCount; s++)
            {
                bool open = s < _requiredSlots;
                string id = open && s < _slots.Length ? _slots[s] : null;
                AvatarSpell spell = string.IsNullOrEmpty(id) ? null : _catalog.FirstOrDefault(x => x.Id == id);
                Sprite obj = spell != null ? L3Object(spell.Id) : null;
                _v2SlotObj[s].sprite = obj; _v2SlotObj[s].enabled = obj != null; _v2SlotObj[s].preserveAspect = true;
                _v2SlotLock[s].enabled = !open && _v2SlotLock[s].sprite != null;
                _v2SlotFrame[s].gameObject.SetActive(open);
                if (spell != null)
                {
                    _v2SlotName[s].text = spell.Name;
                    string cat = L3CategoryNames[Mathf.Clamp(L3CategoryOf(spell.Id), 0, L3CategoryNames.Length - 1)];
                    _v2SlotKind[s].text = cat + "  |  " + StringTable.F("spellloadoutpickerpresenter_libraryv2.cooldown_short", "CD {0}s", CooldownSeconds(spell));      // P2657: the long form ran past the row edge
                }
                else
                {
                    _v2SlotName[s].text = open ? StringTable.T("spellloadoutpickerpresenter_libraryv2.empty_slot", "Empty slot") : LockedSlotText(s);
                    _v2SlotKind[s].text = open ? StringTable.T("spellloadoutpickerpresenter_libraryv2.equip_a_spell", "Equip a spell.") : string.Empty;
                }
                _v2SlotSel[s].sprite = SlRow(!open ? "SL_Row_Locked" : s == _selectedSlot ? "SL_Row_Selected" : "SL_Row_Empty");
            }
            _v2Counter.text = StringTable.F("spellloadoutpickerpresenter_libraryv2.loadout_counter", "Loadout {0}/{1}", FilledSlotCount(), _requiredSlots);

            // the detail panel: real values from the spell data
            AvatarSpell focusSpell = string.IsNullOrEmpty(_focusedSpellId) ? null : _catalog.FirstOrDefault(s => s.Id == _focusedSpellId);
            _v2DetailObj.enabled = focusSpell != null;
            if (focusSpell != null)
            {
                bool owned = _ownedIds.Contains(focusSpell.Id);
                _v2DetailObj.sprite = L3Object(focusSpell.Id); _v2DetailObj.preserveAspect = true;
                _v2DetailObj.color = owned ? Color.white : new Color(0.5f, 0.5f, 0.55f, 1f);
                _v2Name.text = focusSpell.Name;
                _v2Cooldown.text = CooldownSeconds(focusSpell).ToString();
                _v2StatB.text = CooldownSeconds(focusSpell).ToString();
                _v2StatA.text = StringTable.F("spellloadoutpickerpresenter_libraryv2.magnitude", "Magnitude {0}{1}", focusSpell.Magnitude, (focusSpell.SecondaryMagnitude > 0 ? " / " + focusSpell.SecondaryMagnitude : string.Empty));
                _v2Desc.text = focusSpell.Description ?? string.Empty;
                _v2StatC.text = owned ? StringTable.T("spellloadoutpickerpresenter_libraryv2.unlocked", "Unlocked") : SpellUnlockResolver.UnlockRequirementLabel(focusSpell);
                _v2StatusPlate.sprite = SlSmall(owned ? "SL_Btn_Success_Body" : "SL_Btn_Disabled_Body");
            }
            else { _v2Name.text = _v2Cooldown.text = _v2Desc.text = _v2StatA.text = _v2StatB.text = _v2StatC.text = string.Empty; }

            bool ownedFocus = focusSpell != null && _ownedIds.Contains(focusSpell.Id);
            bool held = focusSpell != null && SlotHolding(focusSpell.Id) >= 0;
            bool slotTaken = _selectedSlot >= 0 && _selectedSlot < _slots.Length && !string.IsNullOrEmpty(_slots[_selectedSlot]);
            SetActionState(_l3Equip, ownedFocus && !held && !slotTaken);
            SetActionState(_l3Replace, ownedFocus && !held && slotTaken);
            SetActionState(_l3Remove, held || slotTaken);
        }

        private static int CooldownSeconds(AvatarSpell spell)
        {
            return Mathf.RoundToInt(SpellCooldowns.ClashesFor(spell) * BattleRules.V2ClashSeconds);
        }
    }
}
