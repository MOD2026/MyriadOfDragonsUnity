using System;
using System.Collections.Generic;
using MyriadOfDragons.Empire;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-199: the Avatar level progress surfaces on Progress3DV1: the LEVEL-UP popup over the Victory result, the "wins to next bonus" strip on the Result screen and the
    /// NEXT LEVEL REWARD panel on the Avatar screen. Every number is read from <see cref="PlayerEmpireData"/> (the delta between level N-1 and N); the level itself moves by
    /// the existing +1 per win, so nothing here changes a save or a rule. Presentation only; the logic in <see cref="LevelProgress.For"/> is plain and testable.
    /// </summary>
    public static class LevelProgress
    {
        public const string Kit = "UI/Progress3DV1/pieces/", Fields = "UI/plate_text_fields_progress3dv1";

        /// <summary>P2346 (BS P2339): reaching Avatar level 2, 3 or 4 pays this much Gold, once per level (the level only ever rises: a loss adds 0 levels, a win 1, so each level is reached exactly once and no "granted" marker is needed).</summary>
        public const int LevelGoldFirstLevel = 2, LevelGoldLastLevel = 4, LevelGoldAmount = 100;
        public static int GoldFor(int level) => level >= LevelGoldFirstLevel && level <= LevelGoldLastLevel ? LevelGoldAmount : 0;
        /// <summary>The Gold for every level crossed from <paramref name="levelBefore"/> (exclusive) to <paramref name="levelAfter"/> (inclusive).</summary>
        public static int GoldForLevelsCrossed(int levelBefore, int levelAfter)
        {
            int total = 0;
            for (int crossed = levelBefore + 1; crossed <= levelAfter; crossed++) total += GoldFor(crossed);
            return total;
        }

        public sealed class Info
        {
            public int Level;
            /// <summary>False above the last bonus level (30): the level changes no stat, so the popup shows the level only.</summary>
            public bool StatsApply;
            /// <summary>True when this level grants a bonus (a multiple of 5 up to 30).</summary>
            public bool Tier;
            public int EnergyDelta, HealthDelta, DeckDelta;
            /// <summary>Wins since the last tier level, 0-4 (the "x / 5" of "Wins to next bonus").</summary>
            public int WinsIntoTier;
            /// <summary>The next level that grants a bonus, or 0 when none is left.</summary>
            public int NextBonusLevel;
        }

        /// <summary>The popup content for reaching <paramref name="level"/>: the stat delta between level - 1 and level, read from PlayerEmpireData.</summary>
        public static Info For(int level)
        {
            level = Mathf.Max(1, level);
            int per = PlayerEmpireData.AvatarLevelsPerTier, max = PlayerEmpireData.MaxAvatarBonusLevel;
            var i = new Info { Level = level, StatsApply = level <= max };
            if (!i.StatsApply) return i;
            // CR-199b: the REAL change between level - 1 and level (the cap and the starting HP exactly as the match economy computes them, onboarding taper included), never the tier bonus alone
            PlayerEmpireData before = EmpireAt(level - 1), after = EmpireAt(level);
            i.EnergyDelta = Mathf.Max(0, after.ResourceCap - before.ResourceCap);
            i.HealthDelta = Mathf.Max(0, after.StartingAvatarHealth - before.StartingAvatarHealth);      // a fall (level 5 today: -5) is shown as "No change", never as a bonus
            i.DeckDelta = Mathf.Max(0, after.DeckSlotCount - before.DeckSlotCount);
            i.Tier = i.EnergyDelta > 0 || i.HealthDelta > 0 || i.DeckDelta > 0 || level % per == 0;
            i.WinsIntoTier = level % per;
            int next = (level / per + 1) * per;
            i.NextBonusLevel = next <= max ? next : 0;
            return i;
        }

        private static PlayerEmpireData EmpireAt(int level)
        {
            var e = new PlayerEmpireData(); e.SetLevels(Mathf.Max(1, level), 1, 1, 1); e.InitializeTCGModifiers();
            return e;
        }

        /// <summary>What the next bonus level gives (Avatar screen): the same delta rule applied to that level.</summary>
        public static Info NextBonus(int currentLevel)
        {
            Info now = For(currentLevel);
            return now.NextBonusLevel > 0 ? For(now.NextBonusLevel) : null;
        }

        // ---- shared drawing helpers ----------------------------------------------------------------------------------------------------------------
        public static Sprite Piece(string name) => EmpireSpriteLoader.Load(Kit + name);

        private static readonly Dictionary<string, Sprite> Crops = new Dictionary<string, Sprite>();
        /// <summary>A crop of a kit piece by one of its measured fields (e.g. the blue button of Modal_Confirm_Blue), built once.</summary>
        public static Sprite Crop(string piece, string field)
        {
            string key = piece + "/" + field;
            if (Crops.TryGetValue(key, out Sprite c) && c != null) return c;
            Texture2D tex = Resources.Load<Texture2D>(Kit + piece);
            if (tex == null) return null;
            PlateField f = PlateTextField.Load(piece, field, Fields);
            var r = new Rect(f.x0 * tex.width, (1f - f.y1) * tex.height, (f.x1 - f.x0) * tex.width, (f.y1 - f.y0) * tex.height);      // sprite rects are bottom-left origin
            Sprite s = Sprite.Create(tex, r, new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
            s.name = key;
            Crops[key] = s;
            return s;
        }

        public static Rect FieldOn(string piece, string field, Rect on)
        {
            PlateField f = PlateTextField.Load(piece, field, Fields);
            return new Rect(on.x + f.x0 * on.width, on.y + f.y0 * on.height, (f.x1 - f.x0) * on.width, (f.y1 - f.y0) * on.height);
        }

        public static void Px(RectTransform r, Rect px)
        {
            r.anchorMin = new Vector2(px.xMin / 1920f, 1f - px.yMax / 1080f);
            r.anchorMax = new Vector2(px.xMax / 1920f, 1f - px.yMin / 1080f);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Rect px, bool preserve = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image i = go.GetComponent<Image>();
            i.sprite = sprite; i.raycastTarget = false; i.preserveAspect = preserve;
            if (sprite == null) i.color = Color.clear;
            Px(i.rectTransform, px);
            return i;
        }

        public static Text Label(Transform parent, string name, string text, Rect px, int max, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, int min = 18)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Px((RectTransform)go.transform, px);
            Text t = go.GetComponent<Text>();
            t.font = HomeArtBoundLayout.CinzelBold() ?? MyriadOfDragons.UI.BodyFont.Regular();
            t.text = text; t.fontSize = max; t.fontStyle = FontStyle.Bold; t.color = color; t.alignment = anchor; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Min(min, max); t.resizeTextMaxSize = max;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;      // best-fit already shrinks it into the box; a line that still does not fit is never cut off
            return t;
        }

        /// <summary>The same field grown by <paramref name="extra"/> px, half above and half below (a two-line label in a one-line measured field).</summary>
        private static Rect Taller(Rect r, float extra) => new Rect(r.x, r.y - extra * 0.5f, r.width, r.height + extra);

        public static readonly Color Ivory = new Color(0.95f, 0.92f, 0.82f), Gold = new Color(1f, 0.86f, 0.46f), Navy = new Color(0.05f, 0.09f, 0.2f, 1f);

        private static Sprite _disc;
        private static Sprite DiscSprite()
        {
            if (_disc != null) return _disc;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f - n * 0.5f) / (n * 0.5f), dy = (y + 0.5f - n * 0.5f) / (n * 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * n * 0.5f)));
            }
            tex.Apply();
            _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _disc;
        }

        // ---- 0. what the LEVEL-UP popup shows (plain logic: the list, its order and which of the three wells each uses) --------------------------------
        /// <summary>One real gain of a level: a kit medallion, the value text ("+3", "2/5") and the StringTable key (with its English default) of its label.</summary>
        public readonly struct Gain
        {
            public readonly string Key, Medallion, Value, LabelKey, LabelDefault;
            public Gain(string key, string medallion, string value, string labelKey, string labelDefault) { Key = key; Medallion = medallion; Value = value; LabelKey = labelKey; LabelDefault = labelDefault; }
        }

        /// <summary>CR-499: the gains a level shows, in order: Energy cap, Starting Health, Deck slots (each only when it is above 0); a level that is not a bonus level shows its wins progress; a level above the last bonus level shows none. Never a padded or empty entry.</summary>
        public static List<Gain> GainsFor(Info info)
        {
            var list = new List<Gain>();
            if (info == null || !info.StatsApply) return list;
            if (info.Tier)
            {
                if (info.EnergyDelta > 0) list.Add(new Gain("Energy", "Medallion_Energy", "+" + info.EnergyDelta, "levelprogresskit.energy_cap", "Resource cap"));
                if (info.HealthDelta > 0) list.Add(new Gain("Health", "Medallion_Heart", "+" + info.HealthDelta, "levelprogresskit.starting_health", "Starting Health"));
                if (info.DeckDelta > 0) list.Add(new Gain("Deck", "Medallion_Star", "+" + info.DeckDelta, "levelprogresskit.deck_slots", "Deck slots"));
            }
            if (list.Count == 0) list.Add(new Gain("Wins", "Medallion_Star", info.WinsIntoTier + "/" + PlayerEmpireData.AvatarLevelsPerTier, "levelprogresskit.wins_to_next_bonus", "Progress to next bonus"));      // a level inside the bonus range with no stat change still shows its wins progress
            return list;
        }

        /// <summary>P2343: what the two side wells of the level-up popup show when the level itself has no stat gain (only the "wins to next bonus" row in the middle well): the next level that grants a bonus, then what that bonus gives
        /// (the first real gain of <see cref="NextBonus"/>: Energy cap, Starting Health or Deck slots). Only data the game computes; empty when there is no next bonus level. Nothing here is a reward, it only says what is coming.</summary>
        public static List<Gain> PreviewGains(Info info)
        {
            var preview = new List<Gain>();
            if (info == null || !info.StatsApply) return preview;
            // P2346 (BS P2339): levels 2 to 4 pay 100 Gold. The popup of such a level shows the Gold just granted, then the next reward ("Next reward: 100 Gold") while a later level still pays one, else the next bonus level
            int granted = GoldFor(info.Level), upcoming = GoldFor(info.Level + 1);
            if (granted > 0) preview.Add(new Gain("LevelGold", "Medallion_Star", "+" + granted, "levelprogresskit.level_reward_gold", "Level reward: Gold"));
            if (upcoming > 0) { preview.Add(new Gain("NextGold", "Medallion_Star", upcoming.ToString(), "levelprogresskit.next_reward_gold", "Next reward: Gold")); return preview; }
            if (info.NextBonusLevel <= 0) return preview;
            preview.Add(new Gain("NextLevel", "Medallion_Star", info.NextBonusLevel.ToString(), "levelprogresskit.next_bonus_level", "Next bonus level"));
            if (preview.Count >= 2) return preview;
            Info next = For(info.NextBonusLevel);
            foreach (Gain coming in GainsFor(next)) if (coming.Key != "Wins") { preview.Add(new Gain("Next" + coming.Key, coming.Medallion, coming.Value, coming.LabelKey, coming.LabelDefault)); break; }
            return preview;
        }

        /// <summary>Which of the three wells (0 left, 1 middle, 2 right) show <paramref name="count"/> gains, centred as a group: 1 uses the middle, 2 the outer two, 3 all; 0 uses none. The other wells are covered.</summary>
        public static int[] SlotsFor(int count) => count <= 0 ? new int[0] : count == 1 ? new[] { 1 } : count == 2 ? new[] { 0, 2 } : new[] { 0, 1, 2 };

        // ---- 1. the LEVEL-UP popup ----------------------------------------------------------------------------------------------------------------
        public const string PopupName = "LevelUpPopup";
        /// <summary>The Panel_LevelUp_Wide rect on the 1920x1080 canvas (the piece at 0.96 scale, centred).</summary>
        public static readonly Rect PopupPanel = new Rect(405f, 235f, 1110f, 551f);      // CR-364: 50 px higher
        public static readonly Rect PopupContinue = new Rect(740f, 806f, 440f, 96f);      // 40 px clear of the result buttons below


        private static readonly System.Collections.Generic.Dictionary<string, Sprite> _toastSliced = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>CR-624: Toast_Plate is 743 x 147 (5.05:1); the strip plates are 580 x 36 / 44, so the plate is a horizontal 3-slice (end caps 150 px native) drawn at its own height ratio instead of stretched 2.6x.</summary>
        private static void ToastSlice(Image im, float rectH)
        {
            if (im == null || im.sprite == null) return;
            Sprite src = im.sprite; const string key = "Toast_Plate|3slice";
            if (!_toastSliced.TryGetValue(key, out Sprite sp) || sp == null)
            {
                // CR-1690 (P1688 item 1): the tour player logged "Could not create sprite (0,0,256,51) from a 256x51 texture": the plate was loaded smaller than its 743 px native width, so the 150 px native end caps were wider than the whole plate. The caps scale with the texture, the rectangle is clamped, and any failure falls back to the plain sprite.
                Rect r = src.rect; float w = Mathf.Min(r.width, src.texture.width - r.x), h = Mathf.Min(r.height, src.texture.height - r.y);
                float cap = Mathf.Min(150f * (r.width / 743f), r.width * 0.45f);
                try { sp = Sprite.Create(src.texture, new Rect(r.x, r.y, w, h), new Vector2(0.5f, 0.5f), src.pixelsPerUnit, 0u, SpriteMeshType.FullRect, new Vector4(cap, 0f, cap, 0f)); }
                catch (System.ArgumentException) { sp = src; }
                _toastSliced[key] = sp;
            }
            im.sprite = sp; im.type = Image.Type.Sliced; im.preserveAspect = false; im.pixelsPerUnitMultiplier = Mathf.Max(1f, src.rect.height / Mathf.Max(1f, rectH));
        }

        public static GameObject ShowLevelUp(Transform parent, int level, Action onContinue)
        {
            Close(parent);
            UiAudio.PlayLevelUp();      // CR-216
            Info info = For(level);
            if (info.Tier) AudioService.PlayUi("Packs4_TierUp");      // CR-321: the tier-up sting joins the level-up (UI_LevelUp stays)
            var root = new GameObject(PopupName, typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false); root.transform.SetAsLastSibling();
            Px((RectTransform)root.transform, new Rect(0f, 0f, 1920f, 1080f));
            Image scrim = root.GetComponent<Image>(); scrim.color = new Color(0f, 0f, 0f, 0.72f); scrim.raycastTarget = true;      // swallows taps meant for the result below
            // P2365: the popup sorts above everything else of the result (the battle canvas is 90): no sibling, such as the beta end card, can draw over it or take its CONTINUE tap
            Canvas popupCanvas = root.AddComponent<Canvas>(); popupCanvas.overrideSorting = true; popupCanvas.sortingOrder = 95; root.AddComponent<GraphicRaycaster>();

            Image panel = Img(root.transform, "Panel", Piece("Panel_LevelUp_Wide"), PopupPanel); panel.preserveAspect = false;
            panel.gameObject.AddComponent<PopIn>();      // CR-364: LEVEL UP pops in (0.4 s)
            Rect ring = FieldOn("Panel_LevelUp_Wide", "ring_window", PopupPanel);
            float d = Mathf.Min(ring.width, ring.height);
            var disc = new Rect(ring.center.x - d * 0.5f, ring.center.y - d * 0.5f, d, d);
            Image bg = Img(root.transform, "RingDisc", DiscSprite(), disc); bg.color = Navy; bg.transform.SetSiblingIndex(panel.transform.GetSiblingIndex());      // behind the ring art: the hole is transparent
            Label(root.transform, "LevelUpTitle", StringTable.T("levelprogresskit.level_up", "LEVEL UP"), new Rect(disc.x + d * 0.1f, disc.y + d * 0.1f, d * 0.8f, d * 0.2f), 24, Ivory, TextAnchor.MiddleCenter, 16);
            Label(root.transform, "LevelNumber", level.ToString(), new Rect(disc.x + d * 0.08f, disc.y + d * 0.33f, d * 0.84f, d * 0.52f), 88, Gold, TextAnchor.MiddleCenter, 30);

            // The popup already has one title and one large level number.  The two banner
            // captions duplicated that information and crowded the three gain windows.

            if (info.Tier && info.StatsApply)      // CR-269: the tier emblem on the popup when a tier is reached
            {
                string[] tp = { "Tier_0_Ring", "Tier_1_Diamonds", "Tier_2_Star", "Tier_3_Spear", "Tier_4_Shield", "Tier_5_Winged" };
                Img(root.transform, "TierEmblem", EmpireSpriteLoader.Load("UI/Badges3DV1/pieces/" + tp[MyriadOfDragons.Save.AchievementFlags.TierOf(level)]), new Rect(PopupPanel.x + 6f, PopupPanel.y + 232f, 112f, 114f), true);
            }

            Rect[] wells = { FieldOn("Panel_LevelUp_Wide", "bar_1", PopupPanel), FieldOn("Panel_LevelUp_Wide", "bar_2", PopupPanel), FieldOn("Panel_LevelUp_Wide", "bar_3", PopupPanel) };
            List<Gain> gains = GainsFor(info);
            int[] slots = SlotsFor(gains.Count);
            // CR-499: a well with no gain is never drawn empty. P2343: when the level shows only its wins row, the two side wells say what is coming (next bonus level, what it gives) instead of two dark bands; with no next bonus they are covered
            List<Gain> coming = gains.Count <= 2 ? PreviewGains(info) : new List<Gain>();      // P2540: also with two gains (a tier level): the free well says what comes next instead of a dark patch
            int comingShown = 0;
            for (int w = 0; w < 3; w++)
            {
                if (Array.IndexOf(slots, w) >= 0) continue;
                if (comingShown < coming.Count) { Gain preview = coming[comingShown++]; GainRow(root.transform, preview.Key, preview.Medallion, wells[w], preview.Value, StringTable.T(preview.LabelKey, preview.LabelDefault)); }
                else CoverWell(root.transform, wells[w]);
            }
            for (int g = 0; g < gains.Count; g++) GainRow(root.transform, gains[g].Key, gains[g].Medallion, wells[slots[g]], gains[g].Value, StringTable.T(gains[g].LabelKey, gains[g].LabelDefault));
            if (gains.Count == 0)
            {
                Rect all = Rect.MinMaxRect(wells[0].xMin, wells[1].yMin, wells[2].xMax, wells[1].yMax);
                Label(root.transform, "NoFurtherBonus", StringTable.T("levelprogresskit.no_further_bonus", "No further level bonuses"), Inset(all, 12f), 28, Ivory, TextAnchor.MiddleCenter, 16);
            }

            var btn = new GameObject("ContinueButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btn.transform.SetParent(root.transform, false);
            Px((RectTransform)btn.transform, PopupContinue);
            Image bi = btn.GetComponent<Image>(); bi.sprite = Crop("Modal_Confirm_Blue", "button_left"); bi.preserveAspect = false; bi.color = Color.white;
            btn.GetComponent<Button>().targetGraphic = bi;
            btn.GetComponent<Button>().onClick.AddListener(() => { Close(parent); onContinue?.Invoke(); });
            var lt = Label(btn.transform, "Label", StringTable.T("levelprogresskit.continue", "CONTINUE"), new Rect(0f, 0f, 1f, 1f), 36, Color.white); lt.rectTransform.anchorMin = Vector2.zero; lt.rectTransform.anchorMax = Vector2.one; lt.rectTransform.offsetMin = lt.rectTransform.offsetMax = Vector2.zero;
            lt.rectTransform.offsetMin = new Vector2(14f, 14f); lt.rectTransform.offsetMax = new Vector2(-14f, -14f);
            // CR-378: the celebration: the blue level-up set (rune ring + light shaft) and a burst over the level ring, from the existing RewardFx sheets; the approved level-up sound already played above.
            // RewardFxPlayer draws one still frame under Reduced Motion.
            Vector2 fxAt = disc.center;
            RewardFxPlayer.Play(root.transform, fxAt, RewardFxPlan.For(RewardFxMoment.LevelUp));
            RewardFxPlayer.Play(root.transform, fxAt, new[] { new RewardFxLayer(RewardFxPlan.BurstCoin, new Vector2(300f, 300f), Vector2.zero, 0.2f) });
            foreach (string top in new[] { "LevelUpTitle", "LevelNumber" }) { Transform t = root.transform.Find(top); if (t != null) t.SetAsLastSibling(); }      // P2540: the celebration art (rune ring, coin burst: 300 px over the ring) was added last and covered the title and the level number: the popup showed a faint "LEVEL UP" and no number
            return root;
        }

        public static void Close(Transform parent)
        {
            Transform old = parent != null ? parent.Find(PopupName) : null;
            if (old == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(old.gameObject); else UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        private static Rect Inset(Rect r, float m) => new Rect(r.x + m, r.y + m * 0.5f, r.width - 2f * m, r.height - m);

        private static Sprite _band;
        /// <summary>A plain strip of the panel's own blue stone band (above the wells), stretched over a well that has no gain so the frame is not drawn empty.</summary>
        private static Sprite BandSprite()
        {
            if (_band != null) return _band;
            Texture2D tex = Resources.Load<Texture2D>(Kit + "Panel_LevelUp_Wide");
            if (tex == null) return null;
            var r = new Rect(tex.width * 0.09f, tex.height * (1f - 0.645f), tex.width * 0.30f, tex.height * 0.10f);      // x, y (bottom-left origin), w, h of the band between the ring and the wells
            _band = Sprite.Create(tex, r, new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect); _band.name = "LevelUpBand";
            return _band;
        }

        private static void CoverWell(Transform parent, Rect well)
        {
            Rect r = new Rect(well.x - 34f, well.y - 16f, well.width + 68f, well.height + 32f);      // the frame around the window as well
            Image cover = Img(parent, "WellCover", BandSprite(), r); cover.preserveAspect = false;
        }

        /// <summary>One gained row in a bar well: the kit medallion ring at the left holding the value, the label to its right.</summary>
        private static void GainRow(Transform parent, string key, string medallion, Rect well, string value, string label)
        {
            float h = well.height * 1.45f, w = h * 0.75f;
            var m = new Rect(well.x + 10f, well.center.y - h * 0.5f, w, h);
            Rect hole = FieldOn(medallion, "icon_window", m);
            DiscOn(parent, "Disc_" + key, hole);
            Img(parent, "Medallion_" + key, Piece(medallion), m, true);
            float d = Mathf.Min(hole.width, hole.height);
            Text vt = Label(parent, "Value_" + key, value, new Rect(hole.center.x - d * 0.6f, hole.center.y - d * 0.3f, d * 1.2f, d * 0.6f), 24, Gold, TextAnchor.MiddleCenter, 16);
            vt.horizontalOverflow = HorizontalWrapMode.Overflow;      // CR-199b: "+20" is never clipped
            Label(parent, "Label_" + key, label, new Rect(m.xMax + 8f, well.y + 6f, well.xMax - m.xMax - 18f, well.height - 12f), 22, Ivory, TextAnchor.MiddleLeft);
        }

        /// <summary>Five tier pips (a diamond each) in a bar well: the first <paramref name="filled"/> are lit.</summary>
        private static void TierPips(Transform parent, Rect well, int filled)
        {
            int n = PlayerEmpireData.AvatarLevelsPerTier;
            float s = Mathf.Min(well.height * 0.34f, well.width / (n * 2.1f)), gap = (well.width - n * s) / (n + 1);
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(well.x + gap + i * (s + gap), well.center.y - s * 0.5f, s, s);
                Image p = Img(parent, "TierPip_" + (i + 1), null, r);
                p.color = i < filled ? Gold : new Color(0.18f, 0.2f, 0.28f, 1f);
                p.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
        }

        // ---- 2. the Result progress strip ----------------------------------------------------------------------------------------------------------
        public const string StripName = "KitProgressStrip";

        /// <summary>The "wins to next bonus" strip: left ring = current level, bar = wins into the tier (x of 5), right ring = the next bonus level. No XP numbers.</summary>
        public static GameObject BuildWinsStrip(Transform parent, Rect px, int level)
        {
            Transform old = parent.Find(StripName); if (old != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(old.gameObject); else UnityEngine.Object.DestroyImmediate(old.gameObject); }
            Info info = For(level);
            var root = new GameObject(StripName, typeof(RectTransform)); root.transform.SetParent(parent, false);
            Px((RectTransform)root.transform, new Rect(0f, 0f, 1920f, 1080f));
            if (!info.StatsApply)
            {
                // CR-499: above the last bonus level there is no tier, no next bonus and no bar to fill: one plate with the level, said once ("MAX" and a full bar told nothing)
                var capPlate = new Rect(px.center.x - 290f, px.center.y - 29f, 580f, 58f);      // CR-1296: 58 px (was 44): the 26 px caps touched the plate band lines
                ToastSlice(Img(root.transform, "StripPlate", EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/Toast_Plate"), capPlate), capPlate.height);
                Label(root.transform, "StripText", StringTable.F("levelprogresskit.avatar_level", "AVATAR LEVEL {0}", level), new Rect(capPlate.x + 40f, capPlate.y + 10f, capPlate.width - 80f, capPlate.height - 20f), 24, Ivory, TextAnchor.MiddleCenter, 16);
                return root;
            }
            Rect left = FieldOn("Strip_Progress_Rings", "left_ring", px), right = FieldOn("Strip_Progress_Rings", "right_ring", px), track = FieldOn("Strip_Progress_Rings", "track_window", px);
            DiscOn(root.transform, "LeftDisc", left); DiscOn(root.transform, "RightDisc", right);
            Img(root.transform, "StripArt", Piece("Strip_Progress_Rings"), px).preserveAspect = false;
            Label(root.transform, "LevelNumber", level.ToString(), Shrink(left, 0.12f), 32, Gold, TextAnchor.MiddleCenter, 24);      // 32: a 54 px numeral needs 72 px of line in a 44 px ring window
            bool hasNext = info.StatsApply && info.NextBonusLevel > 0;
            Label(root.transform, "NextBonus", hasNext ? info.NextBonusLevel.ToString() : StringTable.T("levelprogresskit.max", "MAX"), Shrink(right, 0.04f), 38, Gold, TextAnchor.MiddleCenter, 12);      // CR-335: "MAX" fits (it clipped to "MA")
            float frac = hasNext ? info.WinsIntoTier / (float)PlayerEmpireData.AvatarLevelsPerTier : 1f;
            Sprite fillSprite = Crop("Bar_Xp_Filled", "fill_window");
            if (fillSprite != null)
            {
                Image fill = Img(root.transform, "WinsFill", fillSprite, track); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = 0; fill.fillAmount = frac;
                FillAnimator.Run(fill, Mathf.Max(0f, frac - 1f / PlayerEmpireData.AvatarLevelsPerTier), frac, WinsCountUp.Seconds);      // CR-364: the bar fills; CR-374: over 1.5 s with the number counting up beside it
            }
            string line = hasNext ? StringTable.F("levelprogresskit.wins_to_next_bonus_46", "PROGRESS TO NEXT BONUS  {0} / {1}", info.WinsIntoTier, PlayerEmpireData.AvatarLevelsPerTier) : (info.StatsApply ? StringTable.T("levelprogresskit.maximum_bonus_reached_746", "MAXIMUM BONUS REACHED") : StringTable.F("levelprogresskit.avatar_level", "AVATAR LEVEL {0}", level));
            // CR-199b: the line sits on a plate ABOVE the bar, not on the fill
            var plate = new Rect(px.center.x - 290f, px.y - 46f, 580f, 46f);      // CR-1296: taller plate, text inside its inner band
            ToastSlice(Img(root.transform, "StripPlate", EmpireSpriteLoader.Load("UI/Chrome3DV1/pieces/Toast_Plate"), plate), plate.height);
            Text stripText = Label(root.transform, "StripText", line, new Rect(plate.x + 40f, plate.y + 8f, plate.width - 80f, plate.height - 16f), 22, Ivory, TextAnchor.MiddleCenter, 16);
            if (hasNext && info.WinsIntoTier > 0) WinsCountUp.Begin(stripText, Mathf.Max(0, info.WinsIntoTier - 1), info.WinsIntoTier, PlayerEmpireData.AvatarLevelsPerTier);      // CR-374: the count rises with the bar
            return root;
        }

        private static Rect Shrink(Rect r, float f) => new Rect(r.x + r.width * f, r.y + r.height * f, r.width * (1f - 2f * f), r.height * (1f - 2f * f));

        private static void DiscOn(Transform parent, string name, Rect hole)
        {
            float d = Mathf.Min(hole.width, hole.height);
            Image bg = Img(parent, name, DiscSprite(), new Rect(hole.center.x - d * 0.5f, hole.center.y - d * 0.5f, d, d)); bg.color = Navy;
        }

        // ---- 3. the Avatar NEXT LEVEL REWARD panel ------------------------------------------------------------------------------------------------
        public const string RewardName = "NextRewardPanel";

        /// <summary>Panel_NextReward_3: columns Energy cap, Starting Health and "Next bonus at level N" (no slot column). Values read from the next bonus level.</summary>
        public static GameObject BuildNextReward(Transform parent, Rect px, int level)
        {
            var root = new GameObject(RewardName, typeof(RectTransform)); root.transform.SetParent(parent, false);
            Px((RectTransform)root.transform, new Rect(0f, 0f, 1920f, 1080f));
            Info next = NextBonus(level);
            string[] vals = next != null ? new[] { next.EnergyDelta > 0 ? "+" + next.EnergyDelta : "0", next.HealthDelta > 0 ? "+" + next.HealthDelta : "0", next.Level.ToString() } : new[] { "0", "0", StringTable.T("levelprogresskit.max", "MAX") };
            string[] labs = next != null ? new[] { next.EnergyDelta > 0 ? StringTable.T("levelprogresskit.energy_cap", "Resource cap") : StringTable.T("levelprogresskit.energy_no_change", "Resource cap: no change"), next.HealthDelta > 0 ? StringTable.T("levelprogresskit.starting_health", "Starting Health") : StringTable.T("levelprogresskit.health_no_change", "Health: no change"), StringTable.T("levelprogresskit.next_bonus_at_level", "Next bonus at level") } : new[] { StringTable.T("levelprogresskit.energy_cap", "Resource cap"), StringTable.T("levelprogresskit.starting_health", "Starting Health"), StringTable.T("levelprogresskit.maximum_bonus_reached", "Maximum bonus reached") };
            Rect[] holes = { FieldOn("Panel_NextReward_3", "ring_1", px), FieldOn("Panel_NextReward_3", "ring_2", px), FieldOn("Panel_NextReward_3", "ring_3", px) };
            for (int i = 0; i < 3; i++) DiscOn(root.transform, "Disc_" + (i + 1), holes[i]);
            Img(root.transform, "PanelArt", Piece("Panel_NextReward_3"), px).preserveAspect = false;
            for (int i = 0; i < 3; i++)
            {
                float d = Mathf.Min(holes[i].width, holes[i].height);
                Text vt = Label(root.transform, "Value_" + (i + 1), vals[i], new Rect(holes[i].center.x - d * 0.55f, holes[i].center.y - d * 0.45f, d * 1.1f, d * 0.9f), 40, Gold, TextAnchor.MiddleCenter, 14);
                vt.horizontalOverflow = HorizontalWrapMode.Overflow;
                Label(root.transform, "Label_" + (i + 1), labs[i], Taller(FieldOn("Panel_NextReward_3", "label_" + (i + 1), px), 34f), 18, Ivory, TextAnchor.MiddleCenter, 14);
            }
            return root;
        }
    }
}
