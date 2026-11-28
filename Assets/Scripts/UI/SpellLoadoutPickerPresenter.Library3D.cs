using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// The shared logic of the Spell Library / loadout picker (CR-588: the old dais / plinth scene, its turntable and its socket / row / dot layers are removed; the screen is SpellLoadoutPickerPresenter.LibraryV2.cs on the
    /// SpellLibrary3DV1 SL_* pieces). What stays: the category table and filter chips, the visible-list rule (filter, search, sort), the Equip / Remove actions, the shared helpers (L3Image / L3Button / L3Object / PlaceInFrame /
    /// the padlock crop), the action-button state, and the public layout constants that layout tests still read.
    /// The slot count stays SpellLoadoutAutoEquip.RequiredSlotCount via <c>_requiredSlots</c>.
    /// </summary>
    public partial class SpellLoadoutPickerPresenter
    {
        public const float ControlChipWidthForTests = 190f;
        private const string L3Pieces = "UI/SpellLibrary3DV1/pieces/", L3Objects = "UI/SpellObjects3DV1/";

        // ---- legacy layout constants: no screen draws from them any more; they stay public because layout tests still read them (CR-588)
        public static readonly Vector2[] L3SocketRingCenters =
        {
            new Vector2(547f, 367f), new Vector2(1252f, 367f), new Vector2(735f, 615f), new Vector2(1080f, 615f), new Vector2(495f, 562f), new Vector2(1312f, 562f),
        };
        public const float L3SocketRingDiameter = 143f;
        public static readonly float[] L3PlinthCenterX = { 285f, 472f, 660f, 847f, 1035f, 1222f, 1410f, 1597f };
        public const float L3PlinthTop = 933f, L3PlinthScale = 0.52f, L3ObjectTop = 760f, L3ObjectW = 140f, L3ObjectH = 190f, L3ObjectMaxW = 170f;
        public static readonly Rect L3SafeArea = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);
        public static readonly Vector4 L3ButtonBox1 = new Vector4(1505f, 510f, 333f, 78f), L3ButtonBox2 = new Vector4(1505f, 590f, 333f, 78f), L3ButtonBox3 = new Vector4(1505f, 670f, 333f, 78f);
        /// <summary>WH-52: the counter, the status text and the confirm button each own a rect in the left margin (x 60-393), clear of the sockets (x 390+), the Back button (y &lt; 128) and the row (y 760+).</summary>
        public static readonly Vector4 L3CounterBox = new Vector4(60f, 138f, 320f, 40f), L3StatusBox = new Vector4(500f, 820f, 950f, 48f), L3ConfirmBox = new Vector4(500f, 900f, 950f, 64f);
        /// <summary>The description rect: the measured stat_row_7 field widened downward to just above the Equip plate (derived from the field, 8 px gap).</summary>
        public const float L3DescriptionBottom = 502f;
        public static readonly Vector4 L3SearchBox = new Vector4(1600f, 34f, 235f, 48f), L3SortBox = new Vector4(1600f, 86f, 235f, 48f);

        private RectTransform _l3Frame;
        private Button _l3Equip, _l3Replace, _l3Remove;
        private Text _l3Search;
        private InputField _l3SearchInput;
        private int _l3Filter, _l3SortMode;
        private Sprite _l3Padlock;

        private static Sprite L3Sprite(string piece)
        {
            Sprite sp = Resources.Load<Sprite>(L3Pieces + piece);
            if (sp == null) Debug.LogWarning("[SpellLibrary3DV1] Missing sprite '" + piece + "'.");
            return sp;
        }

        private static Sprite L3Object(string spellId)
        {
            Sprite sp = string.IsNullOrEmpty(spellId) ? null : Resources.Load<Sprite>(L3Objects + spellId);
            if (sp == null && !string.IsNullOrEmpty(spellId)) Debug.LogWarning("[SpellObjects3DV1] Missing sprite '" + spellId + "'.");
            return sp;
        }

        private Image L3Image(Transform parent, string name, Sprite sp, float x, float y, float w, float h, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            GuildKit.Place((RectTransform)go.transform, x, y, w, h);
            Image img = go.GetComponent<Image>();
            img.sprite = sp; img.preserveAspect = true; img.raycastTarget = raycast;
            img.enabled = sp != null;
            return img;
        }

        private Button L3Button(Image img, UnityEngine.Events.UnityAction onClick)
        {
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img; b.transition = Selectable.Transition.None;
            b.onClick.AddListener(onClick);
            img.raycastTarget = true;
            UiHitArea.Ensure(b);      // CR-230 row 18: 44 px tap target
            TouchTarget.Expand(b);      // CR-516: the Spell Library gate is 88 px (hit area only, the pieces keep their size)
            return b;
        }

        /// <summary>Filter chips (index = chip): 0 All, 1 Damage, 2 Heal, 3 Buff, 4 Control, 5 Utility. The Group chip (6) stays hidden until group spells exist.</summary>
        public static readonly string[] L3CategoryNames = { "All", "Damage", "Heal", "Buff", "Control", "Utility" };

        /// <summary>The one data table of the filter categories (D385): spell id -> its single primary chip. 14 Damage, 5 Heal, 9 Buff, 4 Control, 4 Utility = 36.</summary>
        public static readonly Dictionary<string, int> L3CategoryById = BuildCategoryTable();

        private static Dictionary<string, int> BuildCategoryTable()
        {
            var map = new Dictionary<string, int>();
            void Add(int category, params string[] ids) { foreach (string id in ids) map[id] = category; }
            Add(1, "firestorm", "cinder_lash", "ember_wave", "fault_line", "tempest_brand", "magma_rend", "divine_bolt", "sun_lance", "stone_judgment", "blood_price", "celestial_verdict", "ashfall", "stormchain", "scorched_sky");
            Add(2, "mend", "vital_spark", "renewal", "grave_mend", "aegis_return");
            Add(3, "war_cry", "rallying_gale", "banner_of_ashes", "thunder_decree", "ember_guard", "earthward", "stonewall", "veil_of_zeus", "cleansing_root");
            Add(4, "gale_break", "infernal_mark", "volcanic_prison", "titan_seal");
            Add(5, "leyline_draw", "oracle_sight", "windstep", "seismic_swap");
            return map;
        }

        /// <summary>The chip a spell belongs to (1..5), or 0 for a spell not in the table (it then shows under All only).</summary>
        public static int L3CategoryOf(string spellId) => !string.IsNullOrEmpty(spellId) && L3CategoryById.TryGetValue(spellId, out int c) ? c : 0;

        /// <summary>The six group-spell objects for the later Group chip (SpellObjects3DV1/group/).</summary>
        public static readonly string[] L3GroupObjectIds = { "ashbound_guard", "knights_vigil", "phalanx_oath", "skyward_benediction", "stone_memory", "strategists_signal" };

        public static Sprite L3GroupObject(string id) => Resources.Load<Sprite>(L3Objects + "group/" + id);

        private List<AvatarSpell> L3Visible()
        {
            IEnumerable<AvatarSpell> q = _catalog;
            if (_l3Filter > 0) q = q.Where(s => L3CategoryOf(s.Id) == _l3Filter);
            string text = _l3SearchInput != null ? _l3SearchInput.text : string.Empty;
            if (!string.IsNullOrWhiteSpace(text)) q = q.Where(s => s.Name != null && s.Name.IndexOf(text, System.StringComparison.OrdinalIgnoreCase) >= 0);
            switch (_l3SortMode)
            {
                case 1: q = q.OrderBy(s => s.Name, System.StringComparer.Ordinal); break;
                case 2: q = q.OrderByDescending(s => s.Magnitude).ThenBy(s => s.Name, System.StringComparer.Ordinal); break;
                case 3: q = q.OrderBy(s => SpellCooldowns.ClashesFor(s) * BattleRules.V2ClashSeconds).ThenBy(s => s.Name, System.StringComparer.Ordinal); break;
                default: q = q.OrderBy(s => _ownedIds.Contains(s.Id) ? 0 : 1); break; // owned first, catalogue order kept
            }
            return q.ToList();
        }

        /// <summary>Anchors a canvas-level control to the centre-anchored 1920x1080 frame (box = left, top, width, height in frame px), so it stays in the same place at any aspect.</summary>
        private static void PlaceInFrame(Transform t, Vector4 box)
        {
            var rt = t as RectTransform;
            if (rt == null) return;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(box.x - 960f, 540f - box.y);
            rt.sizeDelta = new Vector2(box.z, box.w);
        }

        private static Sprite CropPadlock(Sprite lockedSocket)
        {
            if (lockedSocket == null || lockedSocket.texture == null) return null;
            Texture2D tex = lockedSocket.texture; // the padlock sits in the middle of the 301x342 piece
            float w = tex.width, h = tex.height;
            return Sprite.Create(tex, new Rect(w * 0.30f, h * 0.30f, w * 0.40f, h * 0.38f), new Vector2(0.5f, 0.5f), 100f);
        }

        // ---- actions: the existing logic, called as it is
        private void EquipFocused()
        {
            if (string.IsNullOrEmpty(_focusedSpellId)) return;
            if (!_ownedIds.Contains(_focusedSpellId) || SlotHolding(_focusedSpellId) >= 0) return;
            SelectSpell(_focusedSpellId);
        }

        private void RemoveFocused()
        {
            if (!string.IsNullOrEmpty(_focusedSpellId) && SlotHolding(_focusedSpellId) >= 0) { SelectSpell(_focusedSpellId); return; }
            if (_selectedSlot >= 0 && _selectedSlot < _slots.Length && !string.IsNullOrEmpty(_slots[_selectedSlot])) SelectSpell(_slots[_selectedSlot]);
        }

        /// <summary>Redraws the screen from the picker's state (the Library V2 layer; nothing before it is built).</summary>
        private void RefreshLibrary3D()
        {
            if (_l3Frame == null) return;
            RefreshLibraryV2();
        }

        /// <summary>Height-first size for an object of the given width / height aspect: height L3ObjectH, width capped at L3ObjectMaxW (uniform scale-down beyond that).</summary>
        public static void L3FitSize(float aspect, out float w, out float h)
        {
            h = L3ObjectH; w = h * aspect;
            if (w > L3ObjectMaxW) { w = L3ObjectMaxW; h = w / aspect; }
        }

        private static void SetActionState(Button b, bool on)
        {
            if (b == null) return;
            b.interactable = on;
            b.targetGraphic.color = on ? Color.white : new Color(0.5f, 0.5f, 0.55f, 1f);
        }
    }
}
