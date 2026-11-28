using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-211 (6): the Avatar screen's first view built as the approved UX44_Avatar_DeckSummary: the hero in the arch frame on the left, then name, the level strip, DECK BONUSES, SPELL LOADOUT orbs,
    /// the BATTLE DECK row and the SPELL LOADOUT button. The data are the screen's own (profile, deck, synergy, equipped spells). The previous layout (INFO / SPELLS / DECK / BONUSES tabs with the
    /// NEXT LEVEL REWARD panel and the look strip) stays underneath and is one tap away (LEVEL INFO), with SUMMARY to come back.</summary>
    public partial class AvatarPresenter
    {
        public const float LevelInfoWidthForTests = 270f;
        public const string SummaryRootName = "AvatarSummaryV2", SummaryPillName = "Btn_SummaryBack";
        private GameObject _summaryRoot;
        private Button _summaryPill;

        private static readonly Color SvGold = new Color(0.96f, 0.80f, 0.42f), SvIvory = new Color(0.96f, 0.92f, 0.82f), SvDim = new Color(0.80f, 0.78f, 0.70f);

        private static Text SvText(Transform p, string name, string text, float x, float y, float w, float h, int size, Color col, bool bold, TextAnchor a = TextAnchor.MiddleLeft)
            => Guild3D.Label(p, name, text, x, y, w, h, size, col, bold, a);

        private static Image SvPiece(Transform p, string name, string kit, string piece, float x, float y, float w, float h = 0f)
            => Guild3D.Piece(p, name, kit, piece, x, y, w, h);

        /// <summary>CR-269: the achievements strip: Frame_TrophyCabinet with five medals, earned bright and unearned dim; the earned flags come from the real data (AchievementFlags.Refresh).</summary>
        private static void BuildAchievements(Transform root, PlayerProfile profile)
        {
            MyriadOfDragons.Save.AchievementFlags.Refresh(profile, CampaignMapPresenter.AllStageIdsForAchievements(), false, MyriadOfDragons.Season.DailyLoginQuestsService.LoginWellCount);
            const float X = 1470f, W = 360f, H = W * 277f / 640f, Y = 1028f - H;      // CR-669 (P669): 360 wide and ending at y 1028 (it started at y 817 and covered cards 8-10 of the BATTLE DECK row, y 750-865); right edge still x 1830
            Image frame = SvPiece(root, "AchievementCabinet", "Badges3DV1", "Frame_TrophyCabinet", X, Y, W, H);
            var medals = new[] { MyriadOfDragons.Save.AchievementFlags.Medal.FirstWin, MyriadOfDragons.Save.AchievementFlags.Medal.FirstEvolve, MyriadOfDragons.Save.AchievementFlags.Medal.GuildJoined, MyriadOfDragons.Save.AchievementFlags.Medal.ChapterCleared, MyriadOfDragons.Save.AchievementFlags.Medal.Login7 };
            string[] pieces = { "Medal_FirstWin", "Medal_FirstEvolve", "Medal_GuildJoined", "Medal_ChapterCleared", "Medal_Login7" };
            float x0 = X + W * 0.14f, span = W * 0.72f, slot = span / 5f, mh = 96f * W / 422f;
            for (int i = 0; i < 5; i++)
            {
                bool earned = MyriadOfDragons.Save.AchievementFlags.Has(medals[i]);
                Image m = SvPiece(root, "Medal_" + medals[i], "Badges3DV1", earned ? pieces[i] : "Medal_Locked", x0 + i * slot + (slot - mh * 0.78f) * 0.5f, Y + H * 0.5f - mh * 0.5f, mh * 0.78f, mh);
                m.color = Color.white;
            }
        }

        private void BuildSummaryV2(PlayerProfile profile)
        {
            if (_canvasObj == null) return;
            var rootGo = new GameObject(SummaryRootName, typeof(RectTransform));
            rootGo.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)rootGo.transform);
            _summaryRoot = rootGo;
            Transform root = rootGo.transform;
            int level = profile != null ? Mathf.Max(1, profile.avatarLevel) : 1;
            CardDatabase db = CardDatabase.Instance;
            var cards = new List<Card>();
            if (profile != null && profile.activeDeckCardIds != null && db != null)
                foreach (string id in profile.activeDeckCardIds) { Card c = db.GetCard(id); if (c != null) cards.Add(c); }

            Image back = SvPiece(root, "Backdrop", "Avatar3DV1", "Panel_Big", 0f, 0f, 1920f, 1080f);
            back.sprite = EmpireSpriteLoader.Load("UI/Cards3DV1/Cards_Backdrop_1920x1080"); back.preserveAspect = false; back.color = new Color(0.6f, 0.6f, 0.66f, 1f);
            back.transform.SetAsFirstSibling();

            // ---- hero in the arch frame ----
            // Kit3DReady only proves that the kit textures were imported. A low-tier or
            // incomplete figure can still leave Avatar3DFigure with no sprite.
            Image heroArtImage = null;
            if (!HasVisible3DHero())
            {
                const float hx = 20f, hy = 56f, hw = 780f, hh = 940f;
                PlateField pw = PlateTextField.Load("Frame_Hero_Arch", "portrait_window", "UI/plate_text_fields_avatar3dv1");
                Image art = new GameObject("HeroArt", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                art.transform.SetParent(root, false); art.raycastTarget = false; art.preserveAspect = true; heroArtImage = art;
                art.sprite = SpriteForLook(CurrentLook(profile)) ?? Resources.Load<Sprite>("UI/Portraits/Sovereign");
                SetPx(art.rectTransform, hx + pw.x0 * hw, hy + pw.y0 * hh, hx + pw.x1 * hw, hy + pw.y1 * hh);
                { var heroLook = CurrentLook(profile); FigureMotionRig.Attach(art, heroLook != null && heroLook.Kind == AvatarAppearance.Kind.Card ? heroLook.Id : "avatar_hero"); }
            }
            // P2338: the 2D hero stands in until the 3D stage has been seen drawing (a stage that shows nothing used to leave the summary with no avatar); once it confirms, the 2D art goes
            if (heroArtImage != null)
            {
                Transform liveFigure = _canvasObj != null ? _canvasObj.transform.Find("Avatar3DLayer/Avatar3DFigure") : null;
                AvatarHeroStage liveStage = liveFigure != null ? liveFigure.GetComponent<AvatarHeroStage>() : null;
                if (liveStage != null) liveStage.OnDrawConfirmed += () => { if (heroArtImage != null) heroArtImage.gameObject.SetActive(false); };
            }
            // Clean v2: the figure stands directly in the scene; the old arch is not drawn.

            // ---- name, crest and the level strip ----
            int tier = MyriadOfDragons.Save.AchievementFlags.TierOf(level);
            string[] tierPieces = { "Tier_0_Ring", "Tier_1_Diamonds", "Tier_2_Star", "Tier_3_Spear", "Tier_4_Shield", "Tier_5_Winged" };
            // CR-582: the tier ring is an empty circle on its own; the avatar's portrait sits inside it (a round mask, head high), the ring drawn over it
            {
                Sprite face = SpriteForLook(CurrentLook(profile)) ?? Resources.Load<Sprite>("UI/Portraits/Sovereign") ?? Resources.Load<Sprite>("UI/Portraits/Paladin");
                if (face != null)
                {
                    var disc = new GameObject("CrestPortrait", typeof(RectTransform), typeof(Image), typeof(Mask));
                    disc.transform.SetParent(root, false);
                    Guild3D.PlaceTopLeft((RectTransform)disc.transform, 836f + 14f, 22f + 15f, 70f, 70f);
                    Image dm = disc.GetComponent<Image>(); dm.sprite = ArcaneUiSprites.Disc(); dm.raycastTarget = false; disc.GetComponent<Mask>().showMaskGraphic = false;
                    var pic = new GameObject("Picture", typeof(RectTransform), typeof(Image)); pic.transform.SetParent(disc.transform, false);
                    Image pi = pic.GetComponent<Image>(); pi.sprite = face; pi.raycastTarget = false; pi.preserveAspect = false;
                    float aspect = face.rect.height / Mathf.Max(1f, face.rect.width), w = 78f;
                    var pr = pi.rectTransform; pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 1f); pr.pivot = new Vector2(0.5f, 1f); pr.anchoredPosition = new Vector2(0f, 4f); pr.sizeDelta = new Vector2(w, w * aspect);
                }
            }
            SvPiece(root, "Crest", "Badges3DV1", tierPieces[tier], 836f, 22f, 98f, 100f);      // CR-269: the tier emblem (one per five levels, 0..5)
            Text nameText = SvText(root, "Name", MyriadOfDragons.UI.MetagameShellProfileBinding.DisplayNameFor(profile != null ? profile.PlayerName : null), 960f, 18f, 760f, 58f, 46, SvGold, true);
            nameText.resizeTextForBestFit = true; nameText.resizeTextMinSize = 24; nameText.resizeTextMaxSize = 46;
            nameText.horizontalOverflow = HorizontalWrapMode.Wrap; nameText.verticalOverflow = VerticalWrapMode.Truncate;
            Rect strip = new Rect(910f, 126f, 700f, 700f * 288f / 1760f);
            BuildTrainingPanel(root, profile, level, strip);      // P2389: the Avatar levels by its training timer; the wins-to-next-level strip no longer applies here

            // ---- DECK BONUSES ----
            SvText(root, "BonusesHeading", StringTable.T("avatarpresenter_summaryv2.deck_bonuses", "DECK BONUSES"), 870f, 240f, 420f, 52f, 34, SvGold, true);
            Image rule1 = SvPiece(root, "BonusesRule", "Settings3DV1", "Rail_Row_Normal", 1120f, 266f, 700f, 3f); rule1.gameObject.SetActive(false);
            Image bp = SvPiece(root, "BonusesPanel", "Settings3DV1", "Rail_Row_Normal", 870f, 290f, 950f, 204f); bp.sprite = null; bp.color = new Color(0.03f, 0.05f, 0.09f, 0.86f);
            SynergyBonus total = FormationSynergy.Calculate(cards);
            var groups = cards.GroupBy(FormationSynergy.TagFor).Where(g => g.Key != SkillTag.None && FormationSynergy.Calculate(g).HasAny).OrderByDescending(g => g.Count()).Take(3).ToList();
            string[] medal = { "Medallion_Energy", "Medallion_Heart", "Medallion_Star" };
            for (int i = 0; i < 3; i++)
            {
                float y = 294f + i * 66f;
                if (i < groups.Count)
                {
                    SynergyBonus b = FormationSynergy.Calculate(groups[i]);
                    var parts = new List<string>();
                    if (b.AttackBonus > 0) parts.Add(StringTable.F("avatarpresenter_summaryv2.atk", "+{0} ATK", b.AttackBonus));
                    if (b.HealthBonus > 0) parts.Add(StringTable.F("avatarpresenter_summaryv2.hp", "+{0} HP", b.HealthBonus));
                    SvPiece(root, "BonusIcon_" + i, "Progress3DV1", medal[i], 900f, y + 2f, 60f, 60f);
                    SvText(root, "BonusName_" + i, System.Text.RegularExpressions.Regex.Replace(groups[i].Key.ToString(), "(?<=[a-z])(?=[A-Z])", " "), 984f, y - 2f, 440f, 34f, 26, SvIvory, true);      // P2528: 26 px in 34 (the 28 px name touched its sub line)      // CR-590: 32 tall, the sub line starts 4 px below
                    SvText(root, "BonusSub_" + i, StringTable.F("avatarpresenter_summaryv2.in_the_deck", "x{0} in the deck", groups[i].Count()), 984f, y + 36f, 440f, 26f, 20, SvDim, false);
                    SvText(root, "BonusValue_" + i, string.Join("  ", parts), 1440f, y + 10f, 360f, 44f, 26, SvGold, true, TextAnchor.MiddleRight);
                }
            }
            if (groups.Count == 0) SvText(root, "NoBonuses", StringTable.T("avatarpresenter_summaryv2.no_active_bonuses", "No active bonuses"), 900f, 340f, 880f, 50f, 28, SvDim, false, TextAnchor.MiddleCenter);
            SynergyTextForTests = groups.Count == 0 ? StringTable.T("avatarpresenter_summaryv2.no_active_bonuses", "No active bonuses") : StringTable.F("avatarpresenter_summaryv2.total", "Total: {0}", PlayerFacingTotal(total));

            // ---- SPELL LOADOUT orbs ----
            SvText(root, "SpellHeading", StringTable.T("avatarpresenter_summaryv2.spell_loadout", "SPELL LOADOUT"), 870f, 502f, 420f, 52f, 34, SvGold, true);
            Image rule2 = SvPiece(root, "SpellRule", "Settings3DV1", "Rail_Row_Normal", 1150f, 526f, 670f, 3f); rule2.gameObject.SetActive(false);
            List<AvatarSpell> catalog = AvatarSpell.CreateCatalog();
            // P2317d (AD-79): exactly four slot visuals at every level. The slots this level has (SpellLoadoutAutoEquip.RequiredSlotCount: 3, 4 from level 10) show the loadout as the match reads it
            // (CapEquippedIds); a slot the level has not earned yet is the same ring, subdued, with a small lock and "Unlocks at Avatar Level 10" - never an empty usable slot.
            bool formationDoctrine = SpellLoadoutAutoEquip.HasFormationDoctrine(profile);      // P2385: slots = 1 + research FD-01 + Avatar level 10 + level 20
            int openSlots = SpellLoadoutAutoEquip.RequiredSlotCount(level, formationDoctrine);
            List<string> shownIds = SpellLoadoutAutoEquip.CapEquippedIds(profile != null ? profile.equippedSpellIds : null, level, formationDoctrine);
            for (int i = 0; i < SpellLoadoutAutoEquip.MaxSlotCount; i++)
            {
                float x = 904f + i * 141f;
                bool slotOpen = i < openSlots;
                string id = slotOpen && i < shownIds.Count ? shownIds[i] : null;
                AvatarSpell spell = id == null ? null : catalog.FirstOrDefault(s => s.Id == id);
                // the ring is the Avatar3DV1 Ring_Small (3D kit); an empty slot keeps a dimmed ring so the row always reads as the loadout
                Image orbRing = SvPiece(root, "SpellOrb_" + i, "Avatar3DV1", "Ring_Small", x, 556f, 125f, 125f); orbRing.preserveAspect = true; orbRing.color = spell != null ? Color.white : slotOpen ? new Color(1f, 1f, 1f, 0.35f) : new Color(0.55f, 0.55f, 0.6f, 0.45f);
                if (!slotOpen)
                {
                    Image slotLock = SvPiece(root, "SpellLock_" + i, "ActivitiesHub3DV1", "Icon_Lock", x + 41f, 556f + 41f, 43f, 43f); slotLock.preserveAspect = true;
                }
                if (spell != null)
                {
                    // the spell is the borderless 3D object (SpellObjects3DV1), fitted inside the ring with preserveAspect and no extra frame
                    Image icon = new GameObject("SpellIcon_" + i, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    icon.transform.SetParent(root, false); icon.raycastTarget = false; icon.preserveAspect = true; icon.sprite = SpellLoadoutPickerPresenter.SpellIcon(spell); icon.enabled = icon.sprite != null; icon.color = Color.white;
                    SetPx(icon.rectTransform, x + 16f, 572f, x + 109f, 665f);
                }
            }

            // P2385: one list of what is still missing, right of the orbs (one line per locked slot, in slot order): "Slot 2: research FD-01 in the Academy", "Slot 3: Avatar level 10", "Slot 4: Avatar level 20"
            List<string> unmetRequirements = SpellLoadoutAutoEquip.UnmetSlotRequirements(level, formationDoctrine);
            if (unmetRequirements.Count > 0)
            {
                var unmetLines = new List<string>();
                for (int u = 0; u < unmetRequirements.Count; u++)
                {
                    int lockedSlotNumber = openSlots + u + 1;
                    unmetLines.Add(unmetRequirements[u] == SpellLoadoutAutoEquip.FormationDoctrineNodeId
                        ? StringTable.F("avatarpresenter_summaryv2.slot_research", "Slot {0}: research FD-01 in the Academy", lockedSlotNumber)
                        : StringTable.F("avatarpresenter_summaryv2.slot_level", "Slot {0}: Avatar level {1}", lockedSlotNumber, unmetRequirements[u]));
                }
                SvText(root, "SpellUnlockList", string.Join("\n", unmetLines), 1470f, 556f, 380f, 125f, 22, SvDim, false, TextAnchor.MiddleLeft);
            }

            // ---- BATTLE DECK ----
            SvText(root, "DeckHeading", StringTable.F("avatarpresenter_summaryv2.battle_deck", "BATTLE DECK  {0}", cards.Count), 870f, 692f, 520f, 52f, 34, SvGold, true);
            Image rule3 = SvPiece(root, "DeckRule", "Settings3DV1", "Rail_Row_Normal", 1250f, 716f, 570f, 3f); rule3.gameObject.SetActive(false);
            Sprite handFrame = Resources.Load<Sprite>(CardFaceKitV2.ResourceRoot + "CF2_HandCard_Frame_Small");
            int deckSize = profile?.Empire != null && profile.Empire.DeckSlotCount > 0 ? profile.Empire.DeckSlotCount : PlayerEmpireData.DeckSlotsForBarracksLevel(1);
            deckSize = Mathf.Clamp(deckSize, 1, 15);
            float pitch = Mathf.Min(96f, 950f / deckSize), cw = pitch - 8f, ch = cw * 7f / 5f;
            for (int i = 0; i < deckSize; i++)
            {
                float x = 870f + i * pitch;
                var go = new GameObject("DeckSlot_" + i, typeof(RectTransform));
                go.transform.SetParent(root, false);
                SetPx(go.GetComponent<RectTransform>(), x, 746f, x + cw, Mathf.Min(1038f, 746f + ch));
                if (i >= cards.Count) continue;
                var artGo = new GameObject("Art", typeof(RectTransform), typeof(Image));
                artGo.transform.SetParent(go.transform, false);
                { var art = (RectTransform)artGo.transform; art.anchorMin = new Vector2(0.09f, 0.07f); art.anchorMax = new Vector2(0.91f, 0.93f); art.offsetMin = art.offsetMax = Vector2.zero; }      // CR-590: the art sits inside the frame (its ring is about 9 percent of the width, 7 percent of the height)
                Image ai = artGo.GetComponent<Image>(); ai.sprite = db.GetArt(cards[i]); ai.preserveAspect = true; ai.raycastTarget = false; ai.enabled = ai.sprite != null;      // CR-582: the whole art fitted in the slot (it was cropped to a 0.58 window); the frame draws over it
                var fr = new GameObject("Frame", typeof(RectTransform), typeof(Image));
                fr.transform.SetParent(go.transform, false);
                UISharedFoundation.StretchFull((RectTransform)fr.transform);
                Image fi = fr.GetComponent<Image>(); fi.sprite = handFrame; fi.raycastTarget = false; fi.enabled = handFrame != null;
            }

            BuildAchievements(root, profile);
            WriteAchievementRects(root);

            // ---- the SPELL LOADOUT button, STORY, LEVEL INFO ----
            if (_onOpenSpellLoadout != null)
            {
                // CR-590: the kit layer's own Btn_SpellLoadout (Avatar3DDecor) sat under this one: ONE button stays, this one
                foreach (Button dup in _canvasObj.GetComponentsInChildren<Button>(true))
                    if (dup != null && dup.name == "Btn_SpellLoadout" && !dup.transform.IsChildOf(root)) { dup.gameObject.SetActive(false); UnityEngine.Object.DestroyImmediate(dup.gameObject); }
                Button spells = Guild3D.PieceButton(root, "Btn_SpellLoadout", "SpellLibrary3DV1", "Button_Equip", 1100f, 912f, 296f, 96f, () => NavigateAway(_onOpenSpellLoadout));
                Text t = Guild3D.Field(spells.GetComponent<Image>(), "SpellLibrary3DV1", "Button_Equip", "label", StringTable.T("avatarpresenter_summaryv2.spell_loadout", "SPELL LOADOUT"), 22, SvIvory, true, TextAnchor.MiddleCenter, "Label");
            }
            if (_onOpenStory != null)
            {
                Button story = Guild3D.PieceButton(root, "Btn_Story", "Avatar3DV1", "Pill_Story", 1540f, 30f, 280f, 76f, () => NavigateAway(_onOpenStory));
                Guild3D.Field(story.GetComponent<Image>(), "Avatar3DV1", "Pill_Story", "label", StringTable.T("avatarpresenter_summaryv2.story", "STORY"), 28, SvIvory, true, TextAnchor.MiddleCenter, "Label");
            }
            // Keep the level-info hit area readable after CanvasScaler compression and clear of
            // the bottom achievement/summary controls. 112 authored px remains >= 56 px at the
            // smallest audited 960x540 profile, while its 900..1012 band stays inside the canvas.
            Button info = Guild3D.PieceButton(root, "Btn_LevelInfo", "Avatar3DV1", "Pill_Manage", 870f, 904f, LevelInfoWidthForTests, 112f, () => SetSummaryVisible(false));
            Guild3D.Field(info.GetComponent<Image>(), "Avatar3DV1", "Pill_Manage", "label", StringTable.T("avatarpresenter_summaryv2.level_info", "LEVEL INFO"), 22, SvIvory, true, TextAnchor.MiddleCenter, "Label");

            // the way back from the tabbed view (drawn over it; hidden while the summary shows)
            var pillGo = Guild3D.PieceButton(_canvasObj.transform, SummaryPillName, "Avatar3DV1", "Pill_Manage", 1560f, 940f, 250f, 80f, () => SetSummaryVisible(true));
            Guild3D.Field(pillGo.GetComponent<Image>(), "Avatar3DV1", "Pill_Manage", "label", StringTable.T("avatarpresenter_summaryv2.summary", "SUMMARY"), 24, SvIvory, true, TextAnchor.MiddleCenter, "Label");
            _summaryPill = pillGo;
            SetSummaryVisible(true);
        }

        private bool HasVisible3DHero()
        {
            if (_canvasObj == null) return false;
            Transform figure = _canvasObj.transform.Find("Avatar3DLayer/Avatar3DFigure");
            if (figure == null || !figure.gameObject.activeInHierarchy) return false;
            AvatarHeroStage stage = figure.GetComponent<AvatarHeroStage>();
            if (stage != null && stage.Showing3D) return stage.DrawConfirmed;      // CR-509: the 3D Lady (or a card's 3D figure) is the hero: exactly one hero, so no 2D HeroArt
            Image image = figure.GetComponent<Image>();
            return image != null && image.enabled && image.sprite != null && image.color.a > 0.01f;
        }

        /// <summary>P2338 (tests): confirms the 3D hero's draw the way the stage does after its first frames.</summary>
        public void ConfirmHeroDrawForTests()
        {
            Transform figure = _canvasObj != null ? _canvasObj.transform.Find("Avatar3DLayer/Avatar3DFigure") : null;
            AvatarHeroStage stage = figure != null ? figure.GetComponent<AvatarHeroStage>() : null;
            if (stage != null) stage.ConfirmDrawForTests();
        }

        public bool HeroFallbackVisibleForTests => _summaryRoot != null && _summaryRoot.transform.Find("HeroArt") != null && _summaryRoot.transform.Find("HeroArt").gameObject.activeInHierarchy;

        private static void WriteAchievementRects(Transform root)
        {
            try
            {
                string dir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "artifacts", "mock_avatar_work");
                System.IO.Directory.CreateDirectory(dir);
                var lines = new List<string>();
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "AchievementCabinet" && !t.name.StartsWith("Medal_")) continue;
                    RectTransform r = t as RectTransform; if (r == null) continue;
                    lines.Add(t.name + " anchored=" + r.anchoredPosition + " size=" + r.sizeDelta + " active=" + t.gameObject.activeInHierarchy);
                }
                System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "rects.txt"), lines);
            }
            catch (System.Exception) { }
        }

        /// <summary>Exposed for tests: shows the summary (the first view) or the tabbed view (what MANAGE opens).</summary>
        public void SetSummaryVisibleForTests(bool on) => SetSummaryVisible(on);

        // CR-535: the summary's own full-screen backdrop is a later sibling than the Avatar3DLayer, so the 3D hero (the Lady) was drawn UNDER it and the summary page had no hero at all (HasVisible3DHero skipped the 2D art because the 3D one "was showing"). While the summary is shown, the ONE hero render image stands in the summary root, over the backdrop, in the arch box of UX44; the tabbed view gets it back unchanged.
        private Transform _heroRawHome; private int _heroRawIndex; private Vector2 _heroRawAnchorMin, _heroRawAnchorMax, _heroRawPivot, _heroRawPos, _heroRawSize;
        private static readonly Rect SummaryHeroBox = new Rect(56f, 170f, 800f, 800f);      // square (the render is 1024 x 1024), inside the safe area (x 48..1872, y 32..1048), clear of Back and of the right-hand panels (x 870+)

        private void PlaceHeroForSummary(bool on)
        {
            if (_canvasObj == null) return;
            Transform figure = _canvasObj.transform.Find("Avatar3DLayer/Avatar3DFigure");
            AvatarHeroStage stage = figure != null ? figure.GetComponent<AvatarHeroStage>() : null;
            RawImage raw = stage != null ? stage.Raw : null;
            // P2528 (owner round 4: "the whole avatar went missing"): with avatar_3d_hero off (the player build) there is NO 3D render (Raw is null), and this method returned here: the painted 2D hero (_figureImage) stayed in the Avatar3DLayer, UNDER the summary's later-sibling full-screen backdrop, so the summary page had no hero at all. The 2D figure is lifted to the summary the same way the 3D render is.
            Graphic mover = raw != null ? (Graphic)raw : (_figureImage != null && _figureImage.enabled && _figureImage.sprite != null ? (Graphic)_figureImage : null);
            if (mover == null && _heroRawHome == null) return;
            if (mover == null) mover = _figureImage;
            if (mover == null) return;
            RectTransform rt = mover.rectTransform;
            if (on && _summaryRoot != null)
            {
                if (_heroRawHome == null) { _heroRawHome = mover.transform.parent; _heroRawIndex = mover.transform.GetSiblingIndex(); _heroRawAnchorMin = rt.anchorMin; _heroRawAnchorMax = rt.anchorMax; _heroRawPivot = rt.pivot; _heroRawPos = rt.anchoredPosition; _heroRawSize = rt.sizeDelta; }
                mover.transform.SetParent(_summaryRoot.transform, false);
                mover.transform.SetSiblingIndex(1);      // right above the Backdrop (index 0), under the name, strip and panels
                SetPx(rt, SummaryHeroBox.xMin, SummaryHeroBox.yMin, SummaryHeroBox.xMax, SummaryHeroBox.yMax);
            }
            else if (_heroRawHome != null)
            {
                mover.transform.SetParent(_heroRawHome, false);
                mover.transform.SetSiblingIndex(Mathf.Min(_heroRawIndex, _heroRawHome.childCount - 1));
                rt.anchorMin = _heroRawAnchorMin; rt.anchorMax = _heroRawAnchorMax; rt.pivot = _heroRawPivot; rt.anchoredPosition = _heroRawPos; rt.sizeDelta = _heroRawSize;
                _heroRawHome = null;
            }
        }

        private void SetSummaryVisible(bool on)
        {
            PlaceHeroForSummary(on);
            // the tabbed view's sections live in AvatarBody: shown only while the tabbed view is
            Transform bodyT = _canvasObj != null ? _canvasObj.transform.Find("AvatarBody") : null;
            if (bodyT != null) bodyT.gameObject.SetActive(!on);
            if (_summaryRoot != null) _summaryRoot.SetActive(on);
            if (_summaryPill != null) _summaryPill.gameObject.SetActive(!on);
            // CR-520: the tabbed view's tab buttons belong to the tabbed view. The summary's full-screen backdrop draws above them, and its art does not take taps, so left active they were invisible buttons a tap could still hit.
            if (_canvasObj != null)
                foreach (Transform t in _canvasObj.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("AvatarTab_") || t.name == CloseName || t.name == StoryPillName || t.name.StartsWith("StripSlot_")) t.gameObject.SetActive(!on);      // CR-527: the close X, the STORY pill and the look strip are the tabbed view's too; under the summary backdrop they were invisible buttons
            // the shared Back stays above everything
            Transform header = _canvasObj != null ? _canvasObj.transform.Find("AvatarHeader") : null;
            if (header != null)
            {
                header.SetAsLastSibling();
                Transform title = header.Find("Title"); if (title != null) title.gameObject.SetActive(!on);      // the summary has its own name line; the tabbed view keeps the AVATAR title
            }
        }
    }
}
