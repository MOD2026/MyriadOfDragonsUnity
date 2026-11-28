using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// Manual spell loadout picker. Slot count is tier-unlocked by Avatar level (4/5/6 —
    /// <see cref="SpellLoadoutAutoEquip.RequiredSlotCount"/>). At most one spell per
    /// <see cref="SpellEffect"/>; pool from <see cref="SpellLoadoutSelection.ResolveSelectablePool"/>.
    /// Writes <c>equippedSpellIds</c>.
    /// </summary>
    public partial class SpellLoadoutPickerPresenter : MonoBehaviour
    {
        public const string CanvasName = "SpellLoadoutPickerCanvas";

        private GameObject _canvasObj;
        private Action _onBack;
        private Text _statusText;
        private readonly Dictionary<SpellEffect, string> _slotSelection =
            new Dictionary<SpellEffect, string>();
        private List<AvatarSpell> _pool = new List<AvatarSpell>();
        private int _requiredSlots = SpellLoadoutAutoEquip.StartingSlotCount;
        private int _slotAvatarLevel = 1; private bool _slotFormationDoctrine;      // P2385: what the open slots were read from (the locked rows name what is missing)
        // CR-52 slot model: _slots[i] is the spell id equipped in slot i; _selectedSlot is the slot the next library tap equips into.
        private string[] _slots = new string[6];
        private int _selectedSlot;
        private List<AvatarSpell> _catalog = new List<AvatarSpell>();
        private HashSet<string> _ownedIds = new HashSet<string>();

        public GameObject CanvasObjectForTests => _canvasObj;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public IReadOnlyDictionary<SpellEffect, string> SlotSelectionForTests => _slotSelection;
        public int RequiredSlotsForTests => _requiredSlots;

        public void Initialize(Action onBack)
        {
            _onBack = onBack;
            BuildUI();
            MyriadOfDragons.UI.GuidedTutorial.MetagameCoachMarks.ShowIfFirst(_canvasObj, "spell_library");
        }

        public SpellLoadoutApplyResult ConfirmForTests() => ConfirmSelection();

        public void SelectSpellForTests(string spellId) => SelectSpell(spellId);
        public void SelectSlotForTests(int index) => SelectSlot(index);
        public int SelectedSlotForTests => _selectedSlot;
        public IReadOnlyList<string> SlotsForTests => _slots;

        private void BuildUI()
        {
            TeardownUI();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            PlayerProfile profile = SaveManager.SaveData;
            if (profile != null)
                SpellOwnershipSync.SynchronizeEligibleSpellOwnership(profile);

            int avatarLevel = profile != null && profile.avatarLevel > 0 ? profile.avatarLevel : 1;
            _slotAvatarLevel = avatarLevel; _slotFormationDoctrine = SpellLoadoutAutoEquip.HasFormationDoctrine(profile);
            _requiredSlots = SpellLoadoutSelection.RequiredSlotCount(profile);      // P2385
            _pool = SpellLoadoutSelection.ResolveSelectablePool(profile);
            _catalog = AvatarSpell.CreateCatalog().Where(s => !string.IsNullOrEmpty(s.Id)).ToList();
            _ownedIds = new HashSet<string>(_pool.Where(s => !string.IsNullOrEmpty(s.Id)).Select(s => s.Id));
            PrefillFromEquipped(profile);

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 14;
            CanvasGroup presentationGroup = _canvasObj.AddComponent<CanvasGroup>();
            _canvasObj.AddComponent<PresentationTransitionRunner>()
                .Initialize(presentationGroup);

            Color shellFallback = new Color(0.07f, 0.08f, 0.11f, 1f);
            GameObject backing = new GameObject("BackgroundBacking", typeof(RectTransform), typeof(Image));
            backing.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(backing.GetComponent<RectTransform>());
            Image backingImg = backing.GetComponent<Image>();
            backingImg.color = new Color(shellFallback.r, shellFallback.g, shellFallback.b, 1f);
            backingImg.raycastTarget = false;

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(bg.GetComponent<RectTransform>());
            SpellLoadoutUiLibrary.ApplyFullscreenShell(bg.GetComponent<Image>(), shellFallback);

            _focusedSpellId = _slots.FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? (_pool.Count > 0 ? _pool[0].Id : null);
            BuildHeader(avatarLevel);
            BuildInfoLine();
            BuildConfirmBar();
            RefreshStatus();
            BuildLibraryV2(); // CR-211 (5): the UX86 layout (Library3D.cs keeps the old dais scene and its shared logic); WH-50: the 3D-kit visual layer (SpellLoadoutPickerPresenter.Library3D.cs); it hides the legacy layers it replaces
            ScreenMotion.Attach(_canvasObj.transform, AmbientPreset.GoldDust);      // CR-145: gold dust, press feedback, shine
        }

        private void PrefillFromEquipped(PlayerProfile profile)
        {
            _slots = new string[Mathf.Max(1, _requiredSlots)];
            _selectedSlot = 0;
            _slotSelection.Clear();
            if (profile?.equippedSpellIds != null)
            {
                int avatarLevelForCap = profile.avatarLevel > 0 ? profile.avatarLevel : 1;
                Dictionary<string, AvatarSpell> poolById = _pool
                    .Where(s => !string.IsNullOrEmpty(s.Id))
                    .ToDictionary(s => s.Id);
                var usedEffects = new HashSet<SpellEffect>();
                int n = 0;
                // P2317c: a saved loadout longer than this level's slots is capped by the same rule as the match (Damage, Heal, AvatarStrike, then AttackBuff), not by list order
                foreach (string id in SpellLoadoutAutoEquip.CapEquippedIds(profile.equippedSpellIds, avatarLevelForCap, _slotFormationDoctrine))
                {
                    if (n >= _slots.Length) break;
                    if (string.IsNullOrEmpty(id) || !poolById.TryGetValue(id, out AvatarSpell spell)) continue;
                    if (!usedEffects.Add(spell.Effect)) continue; // one spell per effect type
                    _slots[n++] = spell.Id;
                }
            }
            SyncSelection();
            _selectedSlot = FirstEmptySlot(0);
        }

        /// <summary>Effect -> spell id view of the filled slots (the public test seam <see cref="SlotSelectionForTests"/> and the save order both read it).</summary>
        private void SyncSelection()
        {
            _slotSelection.Clear();
            foreach (string id in _slots)
            {
                if (string.IsNullOrEmpty(id)) continue;
                AvatarSpell spell = _pool.FirstOrDefault(s => s.Id == id);
                if (spell != null) _slotSelection[spell.Effect] = spell.Id;
            }
        }

        private int FilledSlotCount() => _slots.Count(s => !string.IsNullOrEmpty(s));

        /// <summary>First empty slot at or after <paramref name="from"/> (wrapping), else the current selection / slot 0.</summary>
        private int FirstEmptySlot(int from)
        {
            for (int k = 0; k < _slots.Length; k++)
            {
                int i = (from + k) % _slots.Length;
                if (string.IsNullOrEmpty(_slots[i])) return i;
            }
            return Mathf.Clamp(_selectedSlot, 0, _slots.Length - 1);
        }

        private int SlotHolding(string spellId)
        {
            for (int i = 0; i < _slots.Length; i++) if (_slots[i] == spellId) return i;
            return -1;
        }
        // ---- CR-21: approved KIT_SPELL_LOADOUT_V1 (UI/SpellLoadoutKit). All kit art is non-raycast; every text is runtime Cinzel at 22 px or more.
        private static readonly Color Gold = new Color(0.86f, 0.72f, 0.38f);
        private static readonly Color Parchment = new Color(0.95f, 0.92f, 0.82f);

        private string _focusedSpellId;

        private static Image MakeImage(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.preserveAspect = true;      // the legacy layers carry no old-kit art any more (the 3D Spell Library draws everything)
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        private static Text MakeText(Transform parent, string name, string text, int size, Color color, TextAnchor anchor)
        {
            Text t = UISharedFoundation.CreateText(parent, name, text, UITextRole.Body, anchor, color, true, new Vector2(300f, 40f));
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.raycastTarget = false;
            Font cinzel = HomeArtBoundLayout.CinzelBold();
            if (cinzel != null) t.font = cinzel;
            return t;
        }

        /// <summary>Places a rect from pixel edges (left, top, right, bottom) measured in a container of reference size cw x ch.</summary>
        private static void Rel(RectTransform rt, float cw, float ch, float l, float t, float r, float b)
        {
            rt.anchorMin = new Vector2(l / cw, 1f - b / ch);
            rt.anchorMax = new Vector2(r / cw, 1f - t / ch);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static RectTransform MakeContainer(Transform parent, string name, float l, float t, float r, float b)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            Rel(rt, 1920f, 1080f, l, t, r, b);
            return rt;
        }

        /// <summary>The spell's round-icon art: the borderless 3D object UI/SpellObjects3DV1/{spell id} (the only icon set; fit it with preserveAspect, no extra frame). Null when the object is missing: the caller then draws no icon.</summary>
        public static Sprite SpellIcon(AvatarSpell spell)
        {
            if (spell == null || string.IsNullOrEmpty(spell.Id)) return null;
            return EmpireSpriteLoader.Load("UI/SpellObjects3DV1/" + spell.Id);
        }

        private void BuildHeader(int avatarLevel)
        {
            RectTransform topBar = MakeContainer(_canvasObj.transform, "LoadoutHeader", 0f, 0f, 1920f, 140f);

            // The one shared Back (48,32,160x96); the name stays "Btn_Back" because tests look it up.
            UiBackButton.Create(topBar, () =>
            {
                // CR-194.3: unconfirmed picks ask before they are discarded
                PlayerProfile savedProfile = MyriadOfDragons.Data.SaveManager.SaveData;
                // P2327: compared with the loadout as the picker shows it (the same read-time cap as the match), not the raw saved list: the shipped default lists four spells, a level-1 player has three slots
                List<string> saved = savedProfile != null ? SpellLoadoutAutoEquip.CapEquippedIds(savedProfile.equippedSpellIds, savedProfile.avatarLevel > 0 ? savedProfile.avatarLevel : 1, SpellLoadoutAutoEquip.HasFormationDoctrine(savedProfile)) : null;
                bool dirty = false;
                for (int i = 0; i < _slots.Length; i++) { string a = _slots[i], b = saved != null && i < saved.Count ? saved[i] : null; if (!string.IsNullOrEmpty(a) && a != b) dirty = true; }
                if (dirty)
                {
                    ConfirmModal.Show(_canvasObj.transform, StringTable.T("spellloadoutpickerpresenter.leave_the_loadout", "Leave the loadout?"), StringTable.T("spellloadoutpickerpresenter.your_unconfirmed_spell_picks_will_be", "Your unconfirmed spell picks will be lost."), StringTable.T("spellloadoutpickerpresenter.leave", "LEAVE"), StringTable.T("spellloadoutpickerpresenter.stay", "STAY"), () => { TeardownUI(); _onBack?.Invoke(); });
                    return;
                }
                TeardownUI();
                _onBack?.Invoke();
            }, "Btn_Back");

        }

        private void BuildInfoLine()
        {
            RectTransform line = MakeContainer(_canvasObj.transform, "InfoLine", L3StatusBox.x, L3StatusBox.y, L3StatusBox.x + L3StatusBox.z, L3StatusBox.y + L3StatusBox.w); // WH-52: its own clear rect (placed in the 1920x1080 frame)
            float w = L3StatusBox.z, h = L3StatusBox.w;
            // CR-159: the warning diamond is the old SpellLoadout kit's piece (SL_*): the Spell Library kits have no warning marker, so it is not drawn (listed for UX); the line keeps its own text colour
            Image diamond = MakeImage(line, "InfoWarningDiamond");
            diamond.enabled = false; diamond.raycastTarget = false;

            // CR-166: the caption sits on a dark plate (SpellLibrary3DV1 Pill_Filter_Group_Empty, the dark gold-ringed pill), clear of the LOADOUT counter above it (counter y 138-178, plate from y 184)
            Image plate = MakeImage(line, "InfoPlate");
            plate.sprite = EmpireSpriteLoader.Load("UI/SpellLibrary3DV1/pieces/Pill_Filter_Group_Empty"); plate.type = Image.Type.Simple; plate.preserveAspect = false; plate.color = Color.white; plate.raycastTarget = false;
            Rel(plate.rectTransform, L3StatusBox.z, L3StatusBox.w, 0f, 0f, L3StatusBox.z, L3StatusBox.w);
            plate.transform.SetAsFirstSibling();
            _statusText = MakeText(line, "StatusLine", string.Empty, 24, Color.white, TextAnchor.MiddleCenter);
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _statusText.verticalOverflow = VerticalWrapMode.Overflow;
            _statusText.resizeTextForBestFit = true; _statusText.resizeTextMinSize = 18; _statusText.resizeTextMaxSize = 22; // one fixed rect, wrapped, never clipped by an edge
            _statusText.lineSpacing = 0.9f;
            // CR-481: the second block used to override the first (min 16 below the 18 floor, max 24 that wrapped the hint to two lines): one 18..22 range, as the line above says
            UISharedFoundation.ApplyTextShadow(_statusText);
            Rel(_statusText.rectTransform, w, h, w * 0.10f, h * 0.20f, w * 0.90f, h * 0.90f);      // the dark plate's clear inner field
        }

        private void BuildConfirmBar()
        {
            RectTransform bar = MakeContainer(_canvasObj.transform, "ConfirmBar", L3ConfirmBox.x, L3ConfirmBox.y, L3ConfirmBox.x + L3ConfirmBox.z, L3ConfirmBox.y + L3ConfirmBox.w); // WH-52: left-middle, over no object, button or socket

            GameObject confirm = new GameObject("Btn_ConfirmLoadout", typeof(RectTransform), typeof(Image), typeof(Button));
            confirm.transform.SetParent(bar, false);
            Image img = confirm.GetComponent<Image>();
            // CR-159: the SpellLibrary3DV1 button piece (Button_Equip, 379x93 = the plate's 4:1), not the old SL_ConfirmLoadout plate (a flat dark plate from another kit)
            img.sprite = EmpireSpriteLoader.Load("UI/SpellLibrary3DV1/pieces/Button_Equip");
            img.preserveAspect = false;
            img.color = Color.white; TouchTarget.Expand(img);      // CR-752: CONFIRM LOADOUT (68 px tall) reaches 88
            confirm.GetComponent<Button>().onClick.AddListener(() => ConfirmSelection());
            UiHitArea.Ensure(confirm.GetComponent<Button>());
            UISharedFoundation.StretchFull(confirm.GetComponent<RectTransform>());
            Text confirmText = MakeText(confirm.transform, "Text", StringTable.T("spellloadoutpickerpresenter.confirm_loadout", "CONFIRM LOADOUT"), 26, Parchment, TextAnchor.MiddleCenter);
            confirmText.horizontalOverflow = HorizontalWrapMode.Wrap;
            confirmText.verticalOverflow = VerticalWrapMode.Overflow;
            confirmText.resizeTextForBestFit = true; confirmText.resizeTextMinSize = 18; confirmText.resizeTextMaxSize = 22;
            UISharedFoundation.ApplyTextShadow(confirmText);
            PlateField cf = PlateTextField.Load("Button_Equip", "label", "UI/plate_text_fields_spelllibrary3dv1");      // the piece's own measured label field (x 0.14-0.86), grown in y to the plate's inner band
            confirmText.rectTransform.anchorMin = new Vector2(cf.x0, 0.12f); confirmText.rectTransform.anchorMax = new Vector2(cf.x1, 0.88f); confirmText.rectTransform.offsetMin = confirmText.rectTransform.offsetMax = Vector2.zero;
            confirm.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier1Hero;
        }

        private void SelectSlot(int index)
        {
            if (_slots.Length == 0) return;
            _selectedSlot = Mathf.Clamp(index, 0, _slots.Length - 1);
            if (!string.IsNullOrEmpty(_slots[_selectedSlot])) _focusedSpellId = _slots[_selectedSlot];
            RefreshLibrary3D();
            SetStatus($"Slot {_selectedSlot + 1} selected: choose a spell ({FilledSlotCount()}/{_requiredSlots})");
        }

        private void SelectSpell(string spellId)
        {
            AvatarSpell spell = _catalog.FirstOrDefault(s => s.Id == spellId);
            if (spell == null)
            {
                SetStatus($"Not selectable: {spellId}");
                return;
            }

            _focusedSpellId = spell.Id; // the detail panel follows the last spell tapped

            if (!_ownedIds.Contains(spell.Id))
            {
                RefreshLibrary3D();
                SetStatus($"{spell.Name} is locked: {SpellUnlockResolver.UnlockRequirementLabel(spell)}.");
                return;
            }

            int holding = SlotHolding(spell.Id);
            if (holding >= 0)
            {
                _slots[holding] = null; // tapping an equipped spell again takes it out
                _selectedSlot = holding;
            }
            else
            {
                // One spell per effect type: an equipped spell of the same type, in ANOTHER slot, makes way for this one.
                for (int i = 0; i < _slots.Length; i++)
                {
                    if (i == _selectedSlot || string.IsNullOrEmpty(_slots[i])) continue;
                    AvatarSpell other = _catalog.FirstOrDefault(s => s.Id == _slots[i]);
                    if (other != null && other.Effect == spell.Effect) _slots[i] = null;
                }
                _slots[_selectedSlot] = spell.Id;
                _selectedSlot = FirstEmptySlot(_selectedSlot + 1);
            }

            SyncSelection();
            RefreshLibrary3D();
            RefreshStatus();
        }
        private SpellLoadoutApplyResult ConfirmSelection()
        {
            PlayerProfile profile = SaveManager.SaveData;
            int avatarLevel = profile != null && profile.avatarLevel > 0 ? profile.avatarLevel : 1;
            int required = SpellLoadoutSelection.RequiredSlotCount(profile);      // P2385

            List<string> orderedIds = _slots.Where(id => !string.IsNullOrEmpty(id)).ToList();
            if (orderedIds.Count != required)
            {
                var incomplete = new SpellLoadoutApplyResult
                {
                    Status = SpellLoadoutApplyStatus.WrongCount,
                    Message = $"Pick exactly {required} spells (one per effect type). Currently {orderedIds.Count}/{required}.",
                };
                SetStatus(incomplete.Message);
                return incomplete;
            }

            SpellLoadoutApplyResult result = SpellLoadoutSelection.TryApply(profile, orderedIds);
            SetStatus(result.Message);
            if (result.Status == SpellLoadoutApplyStatus.Applied)
                SaveManager.Save();
            return result;
        }
        private void RefreshStatus()
        {
            int filled = FilledSlotCount();
            if (!SpellLoadoutSelection.PoolHasEnoughDistinctEffects(_pool, _requiredSlots))
            {
                SetStatus($"Unlocked pool cannot yet fill {_requiredSlots} distinct effect types — progress further.");
                return;
            }

            if (filled < _requiredSlots)
                SetStatus(StringTable.F("spellloadoutpickerpresenter.slot_pick_hint", "Slot {0}: pick a spell ({1}/{2})", _selectedSlot + 1, filled, _requiredSlots));      // CR-674 (P674): one short line (the long sentence wrapped to two lines past the bottom safe margin)
            else
                SetStatus(StringTable.T("spellloadoutpickerpresenter.ready_confirm_to_save_loadout", "Ready — confirm to save loadout."));
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
                _statusText.text = message ?? string.Empty;
        }

        private static void SetNorm(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public void TeardownUI()
        {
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
}
