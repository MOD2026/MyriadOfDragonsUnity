using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum AvatarStoryState { Loading, Ready, Unavailable }

    /// <summary>The only story-well copy (Avatar_Story_Well_Copy_Handoff): nothing here carries identity,
    /// stats, progression, rewards, currencies, mechanics or navigation.</summary>
    public static class AvatarStoryCopy
    {
        public const string Summary = ""; // CR-89 A1: the lore line had no source on this screen
        public static string Loading => StringTable.T("avatarpresenter.loading_story_u2026", "Loading story\u2026");
        public static string Unavailable => StringTable.T("avatarpresenter.story_unavailable", "The story didn't load. Tap to try again.");
        public static string ReducedMotion => StringTable.T("avatarpresenter.reduced_motion_static_story_presenta", "Reduced Motion: static story presentation.");

        public static string Resolve(AvatarStoryState state, bool reducedMotion)
        {
            string main = state == AvatarStoryState.Loading ? Loading
                : state == AvatarStoryState.Unavailable ? Unavailable : Summary;
            return reducedMotion ? main + "\n" + ReducedMotion : main;
        }
    }

    /// <summary>
    /// Dedicated Avatar screen (Block AC) — read-only live combat economy from Empire readers.
    /// Construction upgrades stay on <see cref="EmpirePresenter"/>.
    /// </summary>
    public partial class AvatarPresenter : MonoBehaviour
    {
        private GameObject _canvasObj;
        private Action _onBackToHome;
        private Action _onOpenSpellLoadout;
        private Action _onOpenStory;
        private PresentationTransitionRunner _presentationTransition;
        private bool _exitRequested;

        /// <param name="onOpenEmpire">Obsolete (D60): ignored; kept so existing callers still compile.</param>
        public void Initialize(Action onBackToHome, Action onOpenEmpire = null, Action onOpenSpellLoadout = null, Action onOpenStory = null)
        {
            _onBackToHome = onBackToHome;
            _onOpenStory = onOpenStory;
            _onOpenSpellLoadout = onOpenSpellLoadout;
            BuildUI();
            ScreenInputGuard.Apply(_canvasObj);
            BuildSummaryV2(SaveManager.SaveData);      // CR-211 (6): the UX44 summary is the first view (built after the input guard, which would nudge its controls)
        }

        public GameObject CanvasObjectForTests => _canvasObj;

        // Approved Avatar kit (APPROVED_ART/AVATAR/KIT_AVATAR_V1_Approved_2026-10-11) under Resources/UI/AvatarKit. Pieces carry no text or numbers; the
        // runtime draws every label and value. D16: only data the game has today (one avatar: portrait, name, level, Starting HP, cap, deck slots).
        private static Sprite Kit(string piece) => Resources.Load<Sprite>("UI/AvatarKit/" + piece);

        private static Image AddKitImage(Transform parent, string name, string piece, float left, float top, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = Kit(piece);
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;
            SetPx(img.rectTransform, left, top, left + width, top + height);
            return img;
        }

        private void BuildUI()
        {
            TeardownUI();
            _exitRequested = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            // Apply Reduced Motion (and audio) so InteractionStateController decorative loops honor Settings.
            PlayerSettingsService.ApplyFromProfile(SaveManager.SaveData);

            Canvas canvas = UISharedFoundation.CreateScreenCanvas("AvatarCanvas", new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            CanvasGroup presentationGroup = _canvasObj.AddComponent<CanvasGroup>();
            _presentationTransition = _canvasObj.AddComponent<PresentationTransitionRunner>();
            _presentationTransition.Initialize(presentationGroup);

            // docs/REVAMP_V2_APPROVAL_REGISTRY.md's `avatar_profile_states_8_distinct.png` row -
            // Zihan direct owner approval, 2026-09-12 (863f2115). Replaces the older
            // "Zihan_City_NO NAMES" placeholder backdrop; no test pins that sprite name, so no
            // locked expectation is broken. Falls back to the same flat colour as before.
            bool kit3D = Kit3DReady();      // with the 3D kit the approved hero-only backdrop is bound directly: the superseded avatar_profile_states_v1 and the shifted kit backdrop are never loaded
            Image avatarBackdrop = UISharedFoundation.CreateFullscreenBackground(_canvasObj.transform,
                kit3D ? HeroBackdropResource : "UI/RevampV2Approved/AvatarProfile/avatar_profile_states_v1", new Color(0.1f, 0.11f, 0.15f));
            // Registered hero-only backdrop replaces that layer when imported (reduced motion falls back to
            // the same raster: the supplied static file is byte-identical); the old art stays the fallback.
            RuntimeBackdropLibrary.TryBindOpaqueBackground(avatarBackdrop, "Avatar", "Avatar",
                backdropName: "Avatar_HeroOnly_Backdrop_1920x1080");

            // CR-557: the legacy non-3D AvatarKit backdrop (Avatar_Backdrop_Clean_1920x1080, a byte-identical copy of the hero-only backdrop) and its shift / mirror are gone.

            BuildHeader();
            BuildBody();
            if (Kit3DReady()) Apply3DKit(SaveManager.SaveData);
            ScreenMotion.Attach(_canvasObj.transform, AmbientPreset.TealMist);      // CR-145: teal mist, press feedback, shine
            // (the Kit3D layer above is built first so the mist sits over the backdrop and under it)     // CR-125: the Avatar3DV1 kit layer over the same data (legacy layers hidden, see LegacyLayersHidden)
        }

        private void BuildHeader()
        {
            GameObject topBar = new GameObject("AvatarHeader", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(_canvasObj.transform, false);
            Image topBg = topBar.GetComponent<Image>();
            topBg.raycastTarget = false;
            topBg.color = Color.clear; // the reference has no header strip (the kit backdrop file was always present, so this was always the live branch)

            RectTransform topRect = topBar.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = Vector2.one;
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.sizeDelta = new Vector2(0f, 136f); // tall enough to hold the shared Back (48,32,160,96) fully inside

            // The one shared Back (48,32,160x96); the name stays "Btn_Back" because tests and Teardown look it up.
            UiBackButton.Create(topBar.transform, () => NavigateAway(_onBackToHome), "Btn_Back");

            Text title = UISharedFoundation.CreateText(topBar.transform, "Title", StringTable.T("avatarpresenter.avatar", "AVATAR"), UITextRole.Display, TextAnchor.MiddleCenter,
                new Color(0.95f, 0.92f, 0.82f), true, new Vector2(800f, 60f));
            title.fontSize = 32;
            if (HomeArtBoundLayout.CinzelBold() != null) title.font = HomeArtBoundLayout.CinzelBold(); // CR-52: headings in Cinzel
            // Reference: "AVATAR" sits to the right of the Back button, not centred.
            title.alignment = TextAnchor.MiddleLeft;
            RectTransform tr = title.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 0.5f);
            tr.pivot = new Vector2(0f, 0.5f);
            tr.sizeDelta = new Vector2(400f, 60f);
            tr.anchoredPosition = new Vector2(236f, -2f);
        }

        private void BuildBody()
        {
            PlayerProfile profile = SaveManager.SaveData;
            string name = profile != null ? profile.playerName : "Sovereign";
            int avatarLevel = 1;
            int cap = 0;
            int turn1 = 0;
            int startHp = 0;
            int deckSlots = 0;
            int castle = 1;
            int barracks = 1;
            int gate = 1;
            int gold = 0;
            int gems = 0;
            int stamina = 0;
            int maxStamina = 0;
            int cardsOwned = 0;

            if (profile != null)
            {
                profile.ApplyDataToEmpire();
                avatarLevel = Mathf.Max(1, profile.avatarLevel);
                cap = profile.Empire.ResourceCap;
                turn1 = profile.Empire.Turn1Resource;
                startHp = profile.Empire.StartingAvatarHealth;
                deckSlots = profile.Empire.DeckSlotCount;
                castle = profile.castleLevel;
                barracks = profile.barracksLevel;
                gate = profile.gateLevel;
                gold = profile.gold;
                gems = MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(profile.gems);
                stamina = profile.stamina;
                maxStamina = profile.maxStamina;
                cardsOwned = CollectionPresenter.CountOwnedCards(profile);
            }

            GameObject panel = new GameObject("AvatarBody", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_canvasObj.transform, false);
            Image panelBg = panel.GetComponent<Image>();
            panelBg.raycastTarget = false;
            // UIUX final handoff: no framed dashboard panel. AvatarBody is a transparent, non-raycast container spanning
            // the canvas; every lane below is placed at its handoff rect (information column on the right, x=1328..1848) and the hero-only
            // backdrop stays the world. One soft scrim behind the lane column keeps text readable over the art.
            panelBg.color = Color.clear;
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;

            BuildStoryWell(panel.transform);

            GameObject laneScrim = new GameObject("AvatarLaneScrim", typeof(RectTransform), typeof(Image));
            laneScrim.transform.SetParent(panel.transform, false);
            Image laneScrimImg = laneScrim.GetComponent<Image>();
            laneScrimImg.raycastTarget = false;
            bool kit = Kit("Avatar_OverviewPanel_Fill_Solid") != null && Kit("Avatar_OverviewPanel_FrameRing") != null;
            if (kit)
            {
                // CR-34 (UX44): the right column is level bar, DECK BONUSES, SPELL LOADOUT and BATTLE DECK on dark plates; the portrait stays in the backdrop's portal.
                laneScrimImg.sprite = null; laneScrimImg.color = Color.clear;
            }
            else
            {
                SetInfoPx(laneScrim.GetComponent<RectTransform>(), 48f, 136f, 616f, 936f);
                // The stats get the approved content-panel frame (the same one Shop's right panel uses), applied after the rect is final.
                Color statsPlate = new Color(0.05f, 0.07f, 0.1f, 0.94f);
                UISharedFoundation.ApplyFramedPanel(laneScrimImg, null, statsPlate, statsPlate, tier: UIDesignTokens.FrameTier.Tier2Section);
            }

            Text nameText = UISharedFoundation.CreateText(panel.transform, "AvatarName", DisplayName(name),
                UITextRole.Display, TextAnchor.MiddleLeft, new Color(0.95f, 0.9f, 0.79f), true, new Vector2(700f, 48f));
            nameText.fontSize = 36;
            nameText.fontStyle = FontStyle.Bold;
            if (HomeArtBoundLayout.CinzelBold() != null) nameText.font = HomeArtBoundLayout.CinzelBold(); // CR-52
            // The approved content-panel frame draws its visible border/corner ornaments inside the plate rect (owner screenshot 20_Avatar,
            // 2026-10-08: title and level sat on the frame's top line, text on its left line, OPEN EMPIRE below its bottom edge). All lanes
            // now sit inside the visible frame: x 1364..1812, y 214..812 (info-column coordinates: left 108, right 556).
            if (kit) { nameText.alignment = TextAnchor.MiddleLeft; nameText.fontSize = 40; SetPx(nameText.rectTransform, 960f, 40f, 1760f, 96f); }  // UX44: top right
            else SetInfoPx(nameText.rectTransform, 108f, 214f, 556f, 262f); // identity lane: name

            Text levelText = UISharedFoundation.CreateText(panel.transform, "AvatarLevel", StringTable.F("avatarpresenter.avatar_level_value", "Avatar Level {0} / 50", avatarLevel),
                UITextRole.Title, TextAnchor.MiddleLeft, new Color(0.72f, 0.66f, 0.56f), true, new Vector2(700f, 36f));
            levelText.fontSize = 24;
            if (HomeArtBoundLayout.CinzelBold() != null) levelText.font = HomeArtBoundLayout.CinzelBold(); // CR-52
            if (kit) { levelText.alignment = TextAnchor.MiddleRight; SetPx(levelText.rectTransform, 1080f, 116f, 1760f, 162f); levelText.resizeTextForBestFit = true; levelText.resizeTextMinSize = 18; levelText.resizeTextMaxSize = 26; levelText.horizontalOverflow = HorizontalWrapMode.Wrap; AddLevelBar(panel.transform, avatarLevel); }
            else SetInfoPx(levelText.rectTransform, 108f, 262f, 556f, 298f); // identity lane: level

            if (kit)
            {
                string featuredName = FeaturedCardNameForTests;
                Text cardName = UISharedFoundation.CreateText(panel.transform, "AvatarFeaturedCard", string.IsNullOrEmpty(featuredName) ? string.Empty : featuredName,
                    UITextRole.Body, TextAnchor.MiddleCenter, new Color(0.86f, 0.72f, 0.38f), true, new Vector2(470f, 40f));
                cardName.fontSize = 22; cardName.fontStyle = FontStyle.Bold; cardName.raycastTarget = false;
                cardName.horizontalOverflow = HorizontalWrapMode.Overflow;
                if (HomeArtBoundLayout.CinzelBold() != null) cardName.font = HomeArtBoundLayout.CinzelBold();
                SetPx(cardName.rectTransform, 202f, 905f, 602f, 945f); // under the portrait (centre x 402, the shifted portal)
            }

            int savedDeck = profile != null && profile.activeDeckCardIds != null ? profile.activeDeckCardIds.Count : 0;
            string combatBlock =
                StringTable.F("avatarpresenter.avatar_cap", "Avatar cap  {0}", cap) + "\n" +
                StringTable.F("avatarpresenter.turn_1_resource", "Turn-1 Resource  {0}", turn1) + "\n" +
                StringTable.F("avatarpresenter.starting_hp", "Starting HP  {0}", startHp) + "\n" +
                StringTable.F("avatarpresenter.deck_slots_saved", "Deck slots  {0}  (saved {1}/{0})", deckSlots, savedDeck);
            Text combatText = UISharedFoundation.CreateText(panel.transform, "CombatStats", combatBlock,
                UITextRole.Body, TextAnchor.UpperLeft, new Color(0.95f, 0.9f, 0.79f), true, new Vector2(700f, 160f));
            combatText.fontSize = 22;
            combatText.enabled = kit ? false : true; // UX44: not part of the summary layout (text kept for readers)
            if (kit) SetPx(combatText.rectTransform, 1200f, 196f, 1676f, 306f);
            else SetInfoPx(combatText.rectTransform, 108f, 308f, 556f, 436f); // combat stats + deck capacity: the deck-slots line lives here

            // D62: the Avatar is the DECK SUMMARY (no Empire buildings): the deck strip, the spell loadout row and the real squad synergy of the current deck.
            BuildDeckSummary(panel.transform, profile);

            // D60: the OPEN EMPIRE button is gone (a duplicate of the Home Empire tile); Avatar only goes Back to its opener.

            if (_onOpenSpellLoadout != null)
            {
                GameObject loadoutBtn = new GameObject("Btn_SpellLoadout", typeof(RectTransform), typeof(Image), typeof(Button));
                loadoutBtn.transform.SetParent(panel.transform, false);
                Image loadoutImg = loadoutBtn.GetComponent<Image>();
                loadoutImg.color = Color.white; // CR-72: never a colour-only button: the approved sprite, else the kit nav plate
                Button loadoutButton = loadoutBtn.GetComponent<Button>();
                if (Kit("Avatar_ManageButton_Empty") == null) HomeV3UiLibrary.ApplyNavTileButton(loadoutButton, loadoutImg);
                loadoutButton.onClick.AddListener(() => NavigateAway(_onOpenSpellLoadout));
                Text loadoutLabel = UISharedFoundation.CreateText(loadoutBtn.transform, "Label", StringTable.T("avatarpresenter.spell_loadout", "SPELL LOADOUT"), UITextRole.Body,
                    TextAnchor.MiddleCenter, new Color(0.95f, 0.9f, 0.79f), true, new Vector2(280f, 40f));
                if (HomeArtBoundLayout.CinzelBold() != null) loadoutLabel.font = HomeArtBoundLayout.CinzelBold(); // CR-72
                if (Kit("Avatar_ManageButton_Empty") != null)
                {
                    // The reference's dark STORY plate (its book icon is at the left: the text sits right of it).
                    loadoutImg.sprite = Kit("Avatar_ManageButton_Empty"); loadoutImg.type = Image.Type.Simple; loadoutImg.color = Color.white;
                    loadoutButton.transition = Selectable.Transition.None;
                    SetPx(loadoutBtn.GetComponent<RectTransform>(), 1032f, 919f, 1701f, 1034f); // CR-66: painting button (1032,919)-(1701,1034)
                    loadoutLabel.fontSize = 22; loadoutLabel.fontStyle = FontStyle.Bold; loadoutLabel.raycastTarget = false;
                    loadoutLabel.resizeTextForBestFit = true; loadoutLabel.resizeTextMinSize = 16; loadoutLabel.resizeTextMaxSize = 22;
                    UISharedFoundation.StretchFull(loadoutLabel.rectTransform);
                    loadoutLabel.rectTransform.offsetMin = new Vector2(60f, 0f); loadoutLabel.rectTransform.offsetMax = new Vector2(-60f, 0f);
                }
                else SetInfoPx(loadoutBtn.GetComponent<RectTransform>(), 108f, 456f, 556f, 524f); // Spell Loadout access
                loadoutBtn.AddComponent<InteractionStateController>().Tier = UIDesignTokens.FrameTier.Tier2Section;
            }
        }

        /// <summary>UX44 level bar: kit medallion with the level and the empty kit bar track (no XP data exists, so nothing is filled).</summary>
        private void AddLevelBar(Transform panel, int level)
        {
            // CR-52: no XP / progress value exists for the Avatar, so the empty bar track is not drawn (hidden, not faked); the medallion keeps the real level.
            AddKitImage(panel, "LevelMedallion", "Avatar_Overview_Medallion", 935f, 98f, 106f, 106f);
            Text n = SummaryText(panel, "LevelMedallionText", level.ToString(), 32, TextAnchor.MiddleCenter, new Color(0.98f, 0.93f, 0.8f), 935f, 98f, 1041f, 204f, true);
            if (HomeArtBoundLayout.CinzelBold() != null) n.font = HomeArtBoundLayout.CinzelBold();
        }

        /// <summary>CR-66: a heading on its own dark plate (never bare text on the art) with the painting's thin gold rule running on to the column's right edge (x 1817).</summary>
        private Text HeadingOnPlate(Transform panel, string textName, string text, Color color, float l, float tp, float r, float b)
        {
            Plate(panel, textName + "Plate", l, tp, r, b);
            var rule = new GameObject(textName + "Rule", typeof(RectTransform), typeof(Image));
            rule.transform.SetParent(panel, false);
            Image ri = rule.GetComponent<Image>(); ri.color = new Color(0.86f, 0.72f, 0.38f, 0.55f); ri.raycastTarget = false;
            float mid = (tp + b) * 0.5f;
            SetPx(ri.rectTransform, r + 10f, mid - 1f, 1817f, mid + 1f);
            return SummaryText(panel, textName, text, 24, TextAnchor.MiddleLeft, color, l + 14f, tp, r - 6f, b, true);
        }

        private void Plate(Transform panel, string name, float l, float tp, float r, float b)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(panel, false);
            Image im = go.GetComponent<Image>(); im.color = new Color(0.035f, 0.045f, 0.065f, 0.9f); im.raycastTarget = false;
            SetPx(im.rectTransform, l, tp, r, b);
            HomeArtBoundLayout.AddGoldEdgeLines(go.transform, 1f);
        }

        public const string SynergyLinesName = "SynergyLines";
        public string SynergyTextForTests { get; private set; }

        private Text SummaryText(Transform parent, string name, string text, int size, TextAnchor anchor, Color color, float l, float tp, float r, float b, bool bold = false)
        {
            Text t = UISharedFoundation.CreateText(parent, name, text, UITextRole.Body, anchor, color, true, new Vector2(r - l, b - tp));
            t.fontSize = size; t.raycastTarget = false; if (bold) t.fontStyle = FontStyle.Bold;
            if (bold && HomeArtBoundLayout.CinzelBold() != null) t.font = HomeArtBoundLayout.CinzelBold(); // CR-52: bold lines here are headings: Cinzel; body text keeps its font
            else if (!bold && HomeArtBoundLayout.CinzelRegular() != null) { t.font = HomeArtBoundLayout.CinzelRegular(); t.lineSpacing = 1.15f; }      // the project body font, never Unity's default sans
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            SetPx(t.rectTransform, l, tp, r, b);
            return t;
        }

        /// <summary>The current battle deck: a 10-card strip, the equipped spell row, and the squad synergy from <see cref="FormationSynergy"/> (existing rules only).</summary>
        /// <summary>The synergy total with spaced, player-facing tag names ("Divine Heal, Tactical Command: +2 ATK / +1 HP").</summary>
        private static string PlayerFacingTotal(SynergyBonus bonus)
        {
            if (!bonus.HasAny) return string.Empty;
            string tags = string.Join(", ", bonus.ActiveTags.Select(tag => System.Text.RegularExpressions.Regex.Replace(tag.ToString(), "(?<=[a-z])(?=[A-Z])", " ")));
            var parts = new List<string>();
            if (bonus.AttackBonus > 0) parts.Add($"+{bonus.AttackBonus} ATK");
            if (bonus.HealthBonus > 0) parts.Add($"+{bonus.HealthBonus} HP");
            return $"{tags}: {string.Join(" / ", parts)}";
        }

        private void BuildDeckSummary(Transform panel, PlayerProfile profile)
        {
            CardDatabase db = CardDatabase.Instance;
            var cards = new List<Card>();
            if (profile != null && profile.activeDeckCardIds != null && db != null)
                foreach (string id in profile.activeDeckCardIds) { Card c = db.GetCard(id); if (c != null) cards.Add(c); }
            Color ivory = new Color(0.95f, 0.9f, 0.79f), gold = new Color(0.86f, 0.72f, 0.38f);

            // UX44 order: DECK BONUSES, SPELL LOADOUT orbs, BATTLE DECK strip (all on the right, x 870..1830).
            Plate(panel, "BonusesPlate", 869f, 236f, 1822f, 500f); // painting: (869,236) to (1822,500)
            HeadingOnPlate(panel, "SpellRowLabel", StringTable.T("avatarpresenter.spell_loadout", "SPELL LOADOUT"), gold, 862f, 508f, 1150f, 542f); // painting heading text (870,519)-(1111,544)
            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            for (int i = 0; i < SpellLoadoutAutoEquip.MaxSlotCount; i++)      // P2317d: four slot visuals, no fifth or sixth
            {
                float x = 907f + i * 141f; // painting: orb pitch 141, first orb x 907
                var go = new GameObject("SpellSlot_" + i, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(panel, false);
                SetPx(go.GetComponent<RectTransform>(), x + 17f, 570f, x + 108f, 661f);
                Image im = go.GetComponent<Image>(); im.raycastTarget = false; im.preserveAspect = true; im.enabled = false;
                string id = profile != null && profile.equippedSpellIds != null && i < profile.equippedSpellIds.Count ? profile.equippedSpellIds[i] : null;
                AvatarSpell spell = id == null ? null : catalog.FirstOrDefault(s => s.Id == id);
                if (spell != null)
                {
                    im.sprite = SpellLoadoutPickerPresenter.SpellIcon(spell); im.enabled = im.sprite != null;      // the borderless 3D spell object (SpellObjects3DV1); the old kit orb ring is gone
                }
            }
            HeadingOnPlate(panel, "DeckStripLabel", $"BATTLE DECK  {cards.Count}", gold, 862f, 696f, 1130f, 732f); // painting heading text (870,700)-(1070,725)
            Sprite handFrame = Resources.Load<Sprite>(CardFaceKitV2.ResourceRoot + "CF2_HandCard_Frame_Small");
            int deckSize = profile?.Empire != null && profile.Empire.DeckSlotCount > 0
                ? profile.Empire.DeckSlotCount
                : MyriadOfDragons.Empire.PlayerEmpireData.DeckSlotsForBarracksLevel(1);
            for (int i = 0; i < deckSize; i++)
            {
                float x = 870f + i * 96f;
                var go = new GameObject("DeckSlot_" + i, typeof(RectTransform));
                go.transform.SetParent(panel, false);
                SetPx(go.GetComponent<RectTransform>(), x, 746f, x + 88f, 890f);
                if (i >= cards.Count) continue;
                var art = new GameObject("Art", typeof(RectTransform), typeof(Image));
                art.transform.SetParent(go.transform, false);
                { var ar = (RectTransform)art.transform; ar.anchorMin = new Vector2(0.09f, 0.07f); ar.anchorMax = new Vector2(0.91f, 0.93f); ar.offsetMin = ar.offsetMax = Vector2.zero; }      // CR-590: inside the frame
                Image ai = art.GetComponent<Image>(); ai.sprite = db.GetArt(cards[i]); ai.preserveAspect = true; ai.raycastTarget = false; ai.enabled = ai.sprite != null;      // CR-143 / CR-582: the whole art fitted in the slot
                var fr = new GameObject("Frame", typeof(RectTransform), typeof(Image));
                fr.transform.SetParent(go.transform, false);
                UISharedFoundation.StretchFull((RectTransform)fr.transform);
                Image fi = fr.GetComponent<Image>(); fi.sprite = handFrame; fi.raycastTarget = false; fi.enabled = handFrame != null;
            }

            // Squad synergy: the real active tags with their effects and the total, or an honest "No active bonuses".
            HeadingOnPlate(panel, "SynergyTitle", StringTable.T("avatarpresenter.deck_bonuses", "DECK BONUSES"), gold, 862f, 206f, 1126f, 234f); // painting heading text (870,204)-(1101,232); the level ring ends at y 204
            SynergyBonus total = FormationSynergy.Calculate(cards);
            var lines = new System.Text.StringBuilder();
            if (!total.HasAny) lines.Append(StringTable.T("avatarpresenter.no_active_bonuses", "No active bonuses"));
            else
            {
                foreach (var g in cards.GroupBy(FormationSynergy.TagFor).Where(g => g.Key != SkillTag.None).OrderByDescending(g => g.Count()))
                {
                    SynergyBonus b = FormationSynergy.Calculate(g);
                    if (!b.HasAny) continue;
                    var parts = new List<string>();
            if (b.AttackBonus > 0) parts.Add(StringTable.F("avatarpresenter.attack_bonus", "+{0} ATK", b.AttackBonus));
            if (b.HealthBonus > 0) parts.Add(StringTable.F("avatarpresenter.health_bonus", "+{0} HP", b.HealthBonus));
                    lines.Append($"{System.Text.RegularExpressions.Regex.Replace(g.Key.ToString(), "(?<=[a-z])(?=[A-Z])", " ")} x{g.Count()}  {string.Join(" ", parts)}\n");
                }
                lines.Append(StringTable.F("avatarpresenter.total", "Total: {0}", PlayerFacingTotal(total))); // CR-89 A1: "Divine Heal, Tactical Command", not the raw enum names
            }
            SynergyTextForTests = lines.ToString();
            SummaryText(panel, SynergyLinesName, SynergyTextForTests, 22, TextAnchor.UpperLeft, ivory, 900f, 270f, 1330f, 494f);
            SummaryText(panel, "SynergySubTitle", StringTable.T("avatarpresenter.squad_synergy", "SQUAD SYNERGY"), 22, TextAnchor.MiddleLeft, gold, 900f, 242f, 1330f, 270f, true);

            // CR-52 (D79): ALL boosts together. Lane boosts and the element edge are read from the rules themselves, never hard-coded copies.
            SummaryText(panel, "LaneBoostTitle", StringTable.T("avatarpresenter.lane_boosts", "LANE BOOSTS"), 22, TextAnchor.MiddleLeft, gold, 1356f, 242f, 1800f, 270f, true);
            LaneBoostTextForTests = LaneBoostLines();
            SummaryText(panel, LaneBoostLinesName, LaneBoostTextForTests, 22, TextAnchor.UpperLeft, ivory, 1356f, 270f, 1800f, 494f);
        }

        public const string LaneBoostLinesName = "LaneBoostLines";
        public string LaneBoostTextForTests { get; private set; }

        /// <summary>Front / Middle / Back lane boosts (CORE_SYSTEMS_CONSTITUTION section G) plus the live element edge. Values come from
        /// <see cref="RepositionRules.LaneAttackBonusFor"/> / <see cref="RepositionRules.LaneHealthBonusFor"/>, <see cref="BattleController.BackLaneEnergyPerCard"/> and
        /// <see cref="LaneBattleResolver.ElementalAdvantageBonus"/>. The constitution's "mono-element lanes +25%" is NOT a rule in the code: the +25% applies when a lane's majority
        /// element COUNTERS the facing lane's majority element (Ktini > Andras > Pnevmas > Ktini), so it is listed as an element edge, not as a mono-lane bonus.</summary>
        public static string LaneBoostLines()
        {
            return StringTable.F("avatarpresenter.front_lane_bonus", "Front  +{0} ATK", RepositionRules.LaneAttackBonusFor(Lane.Front)) + "\n" +
                   StringTable.F("avatarpresenter.middle_lane_bonus", "Middle  +{0} HP", RepositionRules.LaneHealthBonusFor(Lane.Middle)) + "\n" +
                   StringTable.F("avatarpresenter.back_lane_bonus", "Back  +{0} Resource per clash while a Back card lives", BattleV2HudLogic.NumberText(BattleRules.BackLaneResourcePerClash)) + "\n" +
                   StringTable.F("avatarpresenter.element_edge_bonus", "Element edge  +{0}% lane ATK when your lane's majority element counters the lane it faces", Mathf.RoundToInt(LaneBattleResolver.ElementalAdvantageBonus * 100f));
        }

        /// <summary>Information lane column sits on the right; the story-art well owns the left.
        /// Lane coordinates are authored on the original 72..592 column and shifted here.</summary>
        private const float InfoColumnShiftX = 1256f;
        public const string StoryWellName = "AvatarStoryWell";
        public const string StoryPortraitName = "AvatarStoryPortrait";
        // CR-10: the approved Sovereign v2 portrait (Assets/Resources/UI/Portraits/Sovereign, 1024x1536 bust, SHA-256 6a1118f5...). The earlier NPC image
        // UI/AvatarStory/Avatar_StoryPortrait (a rejected, superseded version) is no longer loaded anywhere, not even as a fallback.
        private const string StoryPortraitPath = "UI/Portraits/Sovereign";
        // The portal opening in the kit backdrop: a circle about 570 px across centred near (782,455) on the 1920x1080 canvas.
        // CR-66: the kit backdrop is shifted 380 px left (BackdropShiftX), so its portal ring (outer x 355..1215) lands at -25..835, matching the painting's portrait frame (10..790);
        // the portrait circle, the well and the card name move with it.
        public const float BackdropShiftX = -380f;
        private const float PortalLeft = 117f, PortalTop = 170f, PortalSize = 570f;
        // Source crop of the bust (top-left origin px of the 1024x1536 file): a 960 px square from the top, so the whole head (crown to chin) and the
        // shoulders sit in the circle with the face near its centre. Cropped, never stretched.
        private static readonly RectInt PortalCrop = new RectInt(0, 0, 960, 960);
        // CR-19 (D48): the Avatar picture is the art of the player's highest-rarity OWNED card (ties: higher attack, then card id), derived at runtime from the
        // owned cards; nothing is saved. No cards owned -> the card back. The Sovereign portrait stays the story-dialogue speaker, not the Avatar.
        public static MyriadOfDragons.Cards.Card FeaturedCardFor(PlayerProfile profile, MyriadOfDragons.Cards.CardDatabase db)
        {
            if (profile == null || db == null) return null;
            var ids = new System.Collections.Generic.List<string>();
            if (profile.UsesCollectionV1 && profile.cardProgression != null)
            {
                foreach (CardProgressionRecord r in profile.cardProgression)
                    if (r != null && !string.IsNullOrEmpty(r.cardId) && r.copyCount >= 1) ids.Add(r.cardId);
            }
            else if (profile.cardCollection != null)
            {
                foreach (string id in profile.cardCollection) if (!string.IsNullOrEmpty(id)) ids.Add(id);
            }
            MyriadOfDragons.Cards.Card best = null;
            foreach (string id in ids)
            {
                MyriadOfDragons.Cards.Card c = db.GetCard(id);
                if (c == null) continue;
                if (best == null || c.Rarity > best.Rarity
                    || (c.Rarity == best.Rarity && c.Attack > best.Attack)
                    || (c.Rarity == best.Rarity && c.Attack == best.Attack && string.CompareOrdinal(c.Id, best.Id) < 0))
                    best = c;
            }
            return best;
        }

        /// <summary>CR-20 (display only): the default player name "Sovereign" (PlayerProfile default, frozen; also the story speaker) or an empty name shows "YOUR AVATAR".</summary>
        public static string DisplayName(string playerName) =>
            string.IsNullOrWhiteSpace(playerName) || string.Equals(playerName.Trim(), "Sovereign", System.StringComparison.OrdinalIgnoreCase)
                ? StringTable.T("avatarpresenter.your_avatar", "YOUR AVATAR") : playerName.ToUpperInvariant();

        public string FeaturedCardIdForTests { get; private set; }
        public string FeaturedCardNameForTests { get; private set; }

        // CR-20: crop windows (centre x, centre y, side) as FRACTIONS of the art's width/height, for cards whose face is not in the upper part. Default: a square of 92% of the
        // width centred on x=0.5 with its centre at y=0.34 of the height (the upper 55-65% of the art, face and shoulders). Art wider than tall: centred on the upper third.
        private static readonly System.Collections.Generic.Dictionary<string, Vector3> PortalFocus = new System.Collections.Generic.Dictionary<string, Vector3>
        {
            { "archangel", new Vector3(0.46f, 0.66f, 0.62f) }, // the art is a dive: the face is low in the frame (about y 0.72), above the watermark
        };

        public static Rect PortalCropFor(string cardId, Rect art)
        {
            float w = art.width, h = art.height;
            float cx, cy, side;
            if (!string.IsNullOrEmpty(cardId) && PortalFocus.TryGetValue(cardId, out Vector3 f)) { cx = f.x * w; cy = f.y * h; side = f.z * w; }
            else if (w > h) { cx = 0.5f * w; cy = h / 3f; side = h * 0.66f; }               // wider than tall: upper third
            else { cx = 0.5f * w; cy = 0.34f * h; side = 0.92f * w; }
            side = Mathf.Min(side, Mathf.Min(w, h));
            float x = Mathf.Clamp(cx - side * 0.5f, 0f, w - side);
            float yTop = Mathf.Clamp(cy - side * 0.5f, 0f, h - side);                          // yTop is measured from the top of the art
            return new Rect(art.x + x, art.y + (h - yTop - side), side, side);              // sprite rects are bottom-left based
        }

        /// <summary>Square, upright crop of the card's FULL character art (the CardArt resource) for the portal circle, never stretched; falls back to the card back.</summary>
        private static Sprite FeaturedPortalSprite(MyriadOfDragons.Cards.Card card, MyriadOfDragons.Cards.CardDatabase db)
        {
            Sprite src = card != null && db != null ? db.GetArt(card) : null;
            if (src == null) return ArcaneUiSprites.CardBack();
            Sprite s = Sprite.Create(src.texture, PortalCropFor(card.Id, src.rect), new Vector2(0.5f, 0.5f), src.pixelsPerUnit);
            s.name = card.Id + "_portal_crop";
            return s;
        }

        private static Sprite _portalCircle;

        /// <summary>Texture size of the portal circle sprites: CR-24 raised it from 256 (an upscaled low-res alpha made the mask edge jagged) to 1024.</summary>
        public const int PortalCircleTextureSize = 1024;

        /// <summary>The circle mask over the portal opening: 1024 px, bilinear, with a 1.5 px anti-aliased edge.</summary>
        public static Sprite PortalCircleSprite()
        {
            if (_portalCircle != null) return _portalCircle;
            int n = PortalCircleTextureSize;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "AvatarPortalCircleTex" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * n * 0.5f / 1.5f); // 1.5 px antialiased edge
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _portalCircle = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
            _portalCircle.name = "AvatarPortalCircle";
            return _portalCircle;
        }

        private static Sprite _portalEdgeRing;

        /// <summary>A thin anti-aliased ring (0.97..1.0 of the radius, soft on both edges, 1024 px) drawn over the stencil boundary of the mask: the legacy Mask
        /// clips per screen pixel, so the ring hides that stair-stepping behind a smooth rim.</summary>
        public static Sprite PortalEdgeRingSprite()
        {
            if (_portalEdgeRing != null) return _portalEdgeRing;
            int n = PortalCircleTextureSize;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "AvatarPortalEdgeTex" };
            var px = new Color32[n * n];
            float half = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float outer = Mathf.Clamp01((1f - r) * half / 1.5f);          // soft outer edge
                    float inner = Mathf.Clamp01((r - 0.965f) * half / 3f);         // soft inner edge
                    float a = outer * inner;
                    px[y * n + x] = new Color32(26, 18, 10, (byte)Mathf.RoundToInt(a * 235f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _portalEdgeRing = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
            _portalEdgeRing.name = "AvatarPortalEdgeRing";
            return _portalEdgeRing;
        }

        private static Sprite PortalBust(Sprite full)
        {
            if (full == null) return null;
            Texture2D tex = full.texture;
            float bottom = tex.height - (PortalCrop.y + PortalCrop.height);
            if (bottom < 0f || PortalCrop.xMax > tex.width) return full;
            Sprite crop = Sprite.Create(tex, new Rect(PortalCrop.x, bottom, PortalCrop.width, PortalCrop.height), new Vector2(0.5f, 0.5f), full.pixelsPerUnit);
            crop.name = full.name + "_portal_crop";
            return crop;
        }
        // Left well (48,136)-(688,936): inside the safe area (48,32,1824,1016), clear of Back (header) and of the right column.
        // Kit layout: the well is the portal (centre about x 780, inner diameter about 570); the nameplate overlays its lower part and the story copy sits on the
        // platform steps below. Inside the safe area, left of the overview panel (x >= 1159).
        private const float WellLeft = 115f, WellTop = 150f, WellRight = 695f, WellBottom = 975f;

        private static void SetInfoPx(RectTransform rect, float left, float top, float right, float bottom) =>
            SetPx(rect, left + InfoColumnShiftX, top, right + InfoColumnShiftX, bottom);

        /// <summary>Dedicated, decorative story-portrait well. Holds only the supplied portrait art:
        /// aspect preserved, never raycast, no text, static (no motion to reduce). When the art is
        /// missing the well stays empty - no placeholder, no invented content. The player-avatar
        /// identity (name/level/stats) stays runtime-owned in the information column.</summary>
        private void BuildStoryWell(Transform parent)
        {
            GameObject well = new GameObject(StoryWellName, typeof(RectTransform), typeof(Image));
            well.transform.SetParent(parent, false);
            Image wellBg = well.GetComponent<Image>();
            wellBg.color = Color.clear; // no backing rectangle: its hard right/bottom edge read as a seam against the backdrop
            wellBg.raycastTarget = false;
            SetPx(well.GetComponent<RectTransform>(), WellLeft, WellTop, WellRight, WellBottom);

            MyriadOfDragons.Cards.CardDatabase db = MyriadOfDragons.Cards.CardDatabase.Instance;
            if (db == null)
            {
                var dbGo = new GameObject("AvatarCardDatabase");
                dbGo.transform.SetParent(transform, false);
                db = dbGo.AddComponent<MyriadOfDragons.Cards.CardDatabase>();
                db.Initialize();
            }
            MyriadOfDragons.Cards.Card featured = FeaturedCardFor(SaveManager.SaveData, db);
            FeaturedCardIdForTests = featured != null ? featured.Id : null;
            FeaturedCardNameForTests = featured != null ? featured.DisplayName : null;
            Sprite portrait = FeaturedPortalSprite(featured, db);
            // "AvatarStoryPortrait" is the circular mask over the portal opening; the featured card's art ("Bust") is its child.
            GameObject art = new GameObject(StoryPortraitName, typeof(RectTransform), typeof(Image), typeof(Mask));
            art.transform.SetParent(well.transform, false);
            RectTransform artRect = art.GetComponent<RectTransform>();
            float wellW = WellRight - WellLeft, wellH = WellBottom - WellTop;
            artRect.anchorMin = new Vector2((PortalLeft - WellLeft) / wellW, 1f - (PortalTop + PortalSize - WellTop) / wellH);
            artRect.anchorMax = new Vector2((PortalLeft + PortalSize - WellLeft) / wellW, 1f - (PortalTop - WellTop) / wellH);
            { // CR-89 A1: pull the mask 3% inside the ring so no portrait corner can show past the painted circle
                float inx = (artRect.anchorMax.x - artRect.anchorMin.x) * 0.03f, iny = (artRect.anchorMax.y - artRect.anchorMin.y) * 0.03f;
                artRect.anchorMin = new Vector2(artRect.anchorMin.x + inx, artRect.anchorMin.y + iny);
                artRect.anchorMax = new Vector2(artRect.anchorMax.x - inx, artRect.anchorMax.y - iny);
            }
            artRect.offsetMin = artRect.offsetMax = Vector2.zero;
            Image artImg = art.GetComponent<Image>();
            artImg.sprite = PortalCircleSprite();
            artImg.raycastTarget = false;
            art.GetComponent<Mask>().showMaskGraphic = false;
            GameObject bust = new GameObject("Bust", typeof(RectTransform), typeof(Image));
            bust.transform.SetParent(art.transform, false);
            UISharedFoundation.StretchFull(bust.GetComponent<RectTransform>());
            Image bustImg = bust.GetComponent<Image>();
            bustImg.sprite = portrait;
            bustImg.preserveAspect = true;
            bustImg.raycastTarget = false;
            bustImg.enabled = portrait != null;
            if (portrait != null) MyriadOfDragons.UI.FigureMotionRig.Attach(bustImg, "avatar_" + (featured != null ? featured.Id : "bust"));      // CR-355
            if (portrait != null && portrait.rect.width > 0f && portrait.rect.height > portrait.rect.width)
            { // CR-89 A1: a tall bust fills the circle's width and is top-aligned (the mask crops the rest): no square letterbox
                RectTransform br = bust.GetComponent<RectTransform>();
                float sc = portrait.rect.height / portrait.rect.width;
                br.anchorMin = new Vector2(0f, 1f - sc); br.anchorMax = new Vector2(1f, 1f);
            }

            // CR-24: smooth rim over the mask boundary (slightly larger than the mask so the whole stair-stepped edge sits under it); decorative, non-raycast.
            GameObject edge = new GameObject("AvatarPortalEdge", typeof(RectTransform), typeof(Image));
            edge.transform.SetParent(well.transform, false);
            RectTransform edgeRect = edge.GetComponent<RectTransform>();
            float growX = (artRect.anchorMax.x - artRect.anchorMin.x) * 0.012f, growY = (artRect.anchorMax.y - artRect.anchorMin.y) * 0.012f;
            edgeRect.anchorMin = new Vector2(artRect.anchorMin.x - growX, artRect.anchorMin.y - growY);
            edgeRect.anchorMax = new Vector2(artRect.anchorMax.x + growX, artRect.anchorMax.y + growY);
            edgeRect.offsetMin = edgeRect.offsetMax = Vector2.zero;
            Image edgeImg = edge.GetComponent<Image>();
            edgeImg.sprite = PortalEdgeRingSprite();
            edgeImg.preserveAspect = true;
            edgeImg.raycastTarget = false;

            // Approved story copy (Avatar_Story_Well_Copy_Handoff): a text strip under the art, never over it.
            Text copy = UISharedFoundation.CreateText(well.transform, StoryCopyName, string.Empty,
                UITextRole.Body, TextAnchor.MiddleCenter, new Color(0.85f, 0.82f, 0.7f), true, new Vector2(600f, 96f));
            copy.fontSize = 22;
            copy.raycastTarget = false;
            UISharedFoundation.ApplyTextShadow(copy); // no backing plate any more: the shadow keeps the line legible over the floor art
            RectTransform cr = copy.rectTransform;
            cr.anchorMin = new Vector2(0f, 0f);
            cr.anchorMax = new Vector2(1f, 0f);
            cr.pivot = new Vector2(0.5f, 0f);
            // CR-52: below the featured card's name (y 905..945) on the plinth: absolute y 952..1008, clear of the portrait and of the name.
            cr.offsetMin = new Vector2(16f, WellBottom - 1008f);
            cr.offsetMax = new Vector2(-16f, WellBottom - 952f);
            _storyCopyText = copy;
            // No story feed exists: ready only when the supplied art is really bound, otherwise unavailable.
            SetStoryState(portrait != null ? AvatarStoryState.Ready : AvatarStoryState.Unavailable);
        }

        private Text _storyCopyText;
        public const string StoryCopyName = "AvatarStoryCopy";
        public AvatarStoryState StoryStateForTests { get; private set; }
        public string StoryCopyTextForTests => _storyCopyText != null ? _storyCopyText.text : null;

        /// <summary>Drives the story-well copy (Loading / Ready / Unavailable). Copy only: it never adds
        /// values, progression or navigation. Reduced Motion appends the approved static-presentation note.</summary>
        public void SetStoryState(AvatarStoryState state)
        {
            StoryStateForTests = state;
            if (_storyCopyText == null) return;
            _storyCopyText.text = AvatarStoryCopy.Resolve(state, MotionPolicy.ReduceMotion);
        }

        /// <summary>1920x1080 top-left pixel bounds (left, top, right, bottom) -> anchors on the full-canvas body.</summary>
        private static void SetPx(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = new Vector2(left / 1920f, 1f - bottom / 1080f);
            rect.anchorMax = new Vector2(right / 1920f, 1f - top / 1080f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void NavigateAway(Action destination)
        {
            if (_exitRequested) return;
            _exitRequested = true;

            if (_presentationTransition == null)
            {
                TeardownUI();
                destination?.Invoke();
                return;
            }

            _presentationTransition.AnimateOutAndComplete(() =>
            {
                if (!_exitRequested) return;
                TeardownUI();
                destination?.Invoke();
            });
        }

        public void TeardownUI()
        {
            _presentationTransition?.CancelAndHide();
            _presentationTransition = null;
            if (_canvasObj == null) return;
            // Destroy is deferred in Play Mode; retire the surface first so its old CanvasGroup
            // cannot block the destination during the handoff frame.
            foreach (AvatarHeroStage hero in _canvasObj.GetComponentsInChildren<AvatarHeroStage>(true)) hero.Clear();      // CR-509: release the Lady's render texture, camera and stage explicitly before the page goes
            _canvasObj.SetActive(false);
            if (Application.isPlaying) Destroy(_canvasObj);
            else DestroyImmediate(_canvasObj);
            _canvasObj = null;
        }

        private void OnDestroy() => TeardownUI();
    }
}
