using MyriadOfDragons.Data;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-33: the approved Daily Login kit (KIT_RESULT_DAILY_PASS_V2) bound to the screen. Logic is unchanged: every claim goes through the same
    /// handlers (login: <see cref="DailyLoginQuestsOpenValues.TryClaimLogin"/>, whose D3 rule refuses device-clock credit in real builds; quests: TryClaimQuest).
    /// The login strip is a WINDOW of days around the current one that scrolls: the streak is a running index that pauses and never resets, so a fixed seven would
    /// be wrong. The reward of day d is the tier d mod 6 of the existing table.</summary>
    public partial class DailyLoginQuestsPresenter
    {
        public const string KitBackdropResource = "UI/DailyLogin3DV1/Quests_Backdrop_1920x1080";
        public static string QuestIconResourceForTests(DailyLoginQuestKind kind)
        {
            switch (kind)
            {
                case DailyLoginQuestKind.ClaimLogin: return "UI/Badges3DV1/pieces/Medal_Login7";
                case DailyLoginQuestKind.WinMatches: return "UI/ActivitiesHub3DV1/pieces/Icon_Crown";
                default: return "UI/ActivitiesHub3DV1/pieces/Icon_Swords";
            }
        }
        private const int KitDayCount = DailyLoginQuestsService.LoginWellCount; // MS-50: the strip is one full reward cycle (the data's tier count), not an arbitrary 14
        private const float KitSlotW = 1116f / KitDayCount;
        private const float KitWindowH = 262f;
        private int _kitFirstDay;
        private const float KitMedalW = 124f;
        private const float KitDayY = 168f, KitRewardY = 196f;      // CR-612: a 24 px DAY n strip right under the medallion (it ends at y 168 of the well), the reward line under that strip
        private const float KitCardY = 8f;      // CR-603: the medallion row is 220 px high: medallion, DAY n and the reward line all fit inside it
        private const float KitCardW = 60f, KitCardTop = 24f, KitCardMaxH = 68f; // the tallest frame (Day-7 laurel) is 68 px at this width: the state line starts below it
        private Image[][] _kitRewardIcons = new Image[KitDayCount][];
        private Text[][] _kitRewardTexts = new Text[KitDayCount][];
        private Text[] _questClaimIdle;
        private Rect _kitDayPanel;
        private const string QuestsFields = "UI/plate_text_fields_quests_settings";

        /// <summary>A child rect given in px from the top-left of a parent of <paramref name="pw"/> x <paramref name="ph"/> px, set as anchor fractions (it scales with its parent, never stretches).</summary>
        private static void PlaceLocal(RectTransform r, float x, float y, float w, float h, float pw, float ph)
        {
            r.anchorMin = new Vector2(x / pw, 1f - (y + h) / ph); r.anchorMax = new Vector2((x + w) / pw, 1f - y / ph);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
        private Image[] _kitCardImages, _kitIconImages, _kitCheckImages;
        private float _kitWellH;
        private Text[] _kitDayTexts, _kitStateTexts;
        private Button _kitClaimLoginButton;
        private Text _kitClaimLoginText;

        private bool KitBound => _kitCardImages != null;

        private static Vector4 Px(float l, float t, float w, float h) => new Vector4(l, t, w, h);

        private const string UtilityKitRoot = "UI/UtilityPieces4DV1/DailyLoginQuests/";

        private static Sprite UtilitySprite(string name)
        {
            string path = UtilityKitRoot + name;
            Sprite sprite = Resources.Load<Sprite>(path);
            if (sprite == null) Debug.LogWarning("[DailyLoginQuests] Missing sprite at Resources/" + path);
            return sprite;
        }

        private static Image UtilityPiece(Transform parent, string objectName, string spriteName, float x, float y, float w, float h, Vector4 manifestBorder)
        {
            GameObject piece = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            piece.transform.SetParent(parent, false);
            DeckShellKit.Place((RectTransform)piece.transform, Px(x, y, w, h));
            Image image = piece.GetComponent<Image>();
            image.sprite = UtilitySprite(spriteName);
            image.type = manifestBorder == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
            image.preserveAspect = manifestBorder == Vector4.zero;
            if (image.type == Image.Type.Sliced)
            {
                image.pixelsPerUnitMultiplier = Mathf.Max(1f, (manifestBorder.x + manifestBorder.z) / Mathf.Max(1f, w), (manifestBorder.y + manifestBorder.w) / Mathf.Max(1f, h));
            }
            if (spriteName == "DL_Plate_Pill_Long" || spriteName == "DL_Header_Ribbon")
                image.color = new Color(0.16f, 0.20f, 0.30f, 1f); // style B fallback for the baked-blue utility plates
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Builds the whole screen on the kit. Child names match the legacy build (DailyLoginHeader/Btn_Back, DailyLoginPanel/StreakNodes/LoginWell_i,
        /// DailyLoginPanel/StreakStatusBar/StreakStatus, DailyQuestsPanel/QuestRow_i/...).</summary>
        private void BuildKitUI(Image backdrop)
        {
            // WH-74: the quest screen uses the DailyLogin3DV1 clean backdrop; the retired green arena is not part of this draw path.
            Sprite bd = Resources.Load<Sprite>(KitBackdropResource);
            int newKitPieces = Resources.LoadAll<Sprite>("UI/DailyLogin3DV1/pieces").Length + (bd != null ? 1 : 0);
            Debug.Log("[KIT] Quests old=0 new=" + newKitPieces);
            backdrop.sprite = bd;
            backdrop.color = bd != null ? Color.white : new Color(0.08f, 0.09f, 0.12f);
            backdrop.preserveAspect = false;
            Transform root = _canvasObj.transform;

            // UtilityPieces4DV1 supplies the visual shell; the existing hierarchy and handlers remain unchanged.
            GameObject header = new GameObject("DailyLoginHeader", typeof(RectTransform));
            header.transform.SetParent(root, false);
            UISharedFoundation.StretchFull((RectTransform)header.transform);
            UiBackButton.Create(header.transform, () => { TeardownUI(); _onBackToHome?.Invoke(); });
            UtilityPiece(header.transform, "ResetClockPlate", "DL_Plate_Pill_Long", 1392f, 40f, 464f, 60f, new Vector4(50f, 40f, 50f, 40f));
            { Transform clockRing = header.transform.Find("ResetClockPlateRing"); Image clockRingImage = clockRing != null ? clockRing.GetComponent<Image>() : null; if (clockRingImage != null && clockRingImage.type == Image.Type.Sliced) clockRingImage.pixelsPerUnitMultiplier = 3f; }      // the 48 px border needs a 96 px rect: scaled so it fits the 64 px plate
            _clockText = PassKit.Label(header.transform, "ResetClock", MetagameShellProfileBinding.UtcDayKeyLine(), Px(1404f, 44f, 440f, 42f), 24, TextAnchor.MiddleCenter, true, Color.white);

            GameObject panel = new GameObject("DailyLoginPanel", typeof(RectTransform));
            panel.transform.SetParent(root, false);
            UISharedFoundation.StretchFull((RectTransform)panel.transform);
            UtilityPiece(panel.transform, "TitlePlaque", "DL_Header_Ribbon", 516f, 40f, 888f, 60f, new Vector4(150f, 50f, 150f, 40f));
            Text loginHeading = PassKit.Label(panel.transform, "LoginHeading", StringTable.T("dailyloginquestspresenter_kit.daily_login", "DAILY LOGIN"), Px(360f, 44f, 380f, 64f), 30, TextAnchor.MiddleCenter, true, new Color(1f, 0.9f, 0.62f));
            if (loginHeading != null) loginHeading.gameObject.SetActive(false); // the plaque names the screen; a second title floating left of it read as a stray label (the caption "DAILY LOGIN REWARDS" heads the strip)
            PassKit.Label(panel.transform, "Header", StringTable.T("dailyloginquestspresenter_kit.daily_quests", "DAILY QUESTS"), Px(760f, 46f, 400f, 48f), 30, TextAnchor.MiddleCenter, true, new Color(1f, 0.9f, 0.62f));
            GameObject statusBar = new GameObject("StreakStatusBar", typeof(RectTransform));
            statusBar.transform.SetParent(panel.transform, false);
            UISharedFoundation.StretchFull((RectTransform)statusBar.transform);
            _statusText = PassKit.Label(statusBar.transform, "StreakStatus", DailyLoginQuestsOpenValues.StreakPausedCopy, Px(520f, 1036f, 880f, 36f), 22, TextAnchor.MiddleCenter, true, new Color(0.96f, 0.92f, 0.8f));
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _statusText.verticalOverflow = VerticalWrapMode.Truncate; _statusText.gameObject.SetActive(false);      // CR-183.1b: no "READY - STREAK ..." line on screen

            // the frame at its own 1587:941 aspect; the header and body windows are its measured fields
            _kitFrame = new Rect(64f, 160f, 1792f, 872f);
            // CR-603: ONE framed panel (the Events kit ring + fill) replaces EV_Pass_Card_Frame, whose oval top crossed the caption, and the inner frame
            DeckShellKit.AddPanel(panel.transform, "QuestsPanel", "C_DescriptionPanel_FrameRing", Px(_kitFrame.x, _kitFrame.y, _kitFrame.width, _kitFrame.height));
            PassKit.Label(panel.transform, "LoginCaption", StringTable.T("dailyloginquestspresenter_kit.daily_login_rewards", "DAILY LOGIN REWARDS"), Px(88f, 182f, 700f, 40f), 26, TextAnchor.MiddleLeft, true, new Color(1f, 0.92f, 0.66f));
            PassKit.Label(panel.transform, "LoginCaptionSub", StringTable.T("dailyloginquestspresenter_kit.log_in_each_day_to_claim_special_rew", "Log in each day to claim rewards"), Px(1000f, 184f, 832f, 36f), 22, TextAnchor.MiddleRight, false, new Color(0.95f, 0.9f, 0.78f));
            { var cc = PassKit.Label(panel.transform, "ChestCaption", StringTable.T("dailyloginquestspresenter_kit.chest_contents", "Chest: 300 Gold - 200 Materials - 10 Stamina"), Px(930f, 520f, 540f, 34f), 22, TextAnchor.MiddleRight, false, new Color(1f, 0.92f, 0.66f)); if (cc != null) cc.gameObject.SetActive(false); }
            _kitDayPanel = new Rect(88f, 232f, 1744f, 220f);      // CR-603: seven equal columns, 220 px high, 24 px inside the panel
            GameObject viewport = new GameObject("StreakViewport", typeof(RectTransform));
            viewport.transform.SetParent(panel.transform, false);
            DeckShellKit.Place((RectTransform)viewport.transform, Px(_kitDayPanel.x, _kitDayPanel.y, _kitDayPanel.width, _kitDayPanel.height));
            GameObject nodes = new GameObject("StreakNodes", typeof(RectTransform));
            nodes.transform.SetParent(viewport.transform, false);
            UISharedFoundation.StretchFull((RectTransform)nodes.transform);

            PlayerProfile profile = SaveManager.SaveData;
            _kitFirstDay = (profile != null ? Mathf.Max(0, profile.loginStreakIndex) : 0) / DailyLoginQuestsService.LoginWellCount * DailyLoginQuestsService.LoginWellCount;      // CR-279: the strip is the current 7-day cycle, day 1 first and day 7 last, not a window from yesterday
            _loginWellButtons = new Button[KitDayCount];
            _loginRewardTexts = new Text[KitDayCount];
            _kitCardImages = new Image[KitDayCount]; _kitIconImages = new Image[KitDayCount]; _kitCheckImages = new Image[KitDayCount];
            _kitDayTexts = new Text[KitDayCount]; _kitStateTexts = new Text[KitDayCount];
            for (int i = 0; i < KitDayCount; i++) BuildKitDay(nodes.transform, i);

            BuildKitQuests(root);
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(root, true);
            GuildKit.MoveDemoTagTopRight(root);
#endif
            ScreenMotion.Attach(root, AmbientPreset.GreenEmbers);
            ShineSweepDriver.AttachToMatching(root, name =>
                name == "Btn_Claim" || name.StartsWith("QuestRow_") || name.StartsWith("RewardIcon_"));
        }

        private Rect _kitFrame;
        private float _kitWellW = 216f;

        /// <summary>A measured field of Panel_Quests_Frame as a canvas rect.</summary>
        private Rect FrameField(string field)
        {
            PlateField f = PlateTextField.Load("Panel_Quests_Frame", field, "UI/plate_text_fields_dailylogin3dv1");
            return new Rect(_kitFrame.x + f.x0 * _kitFrame.width, _kitFrame.y + f.y0 * _kitFrame.height, (f.x1 - f.x0) * _kitFrame.width, (f.y1 - f.y0) * _kitFrame.height);
        }

        private void BuildKitDay(Transform nodes, int i)
        {
            // CR-177: the window is one strip of six cells; each cell: the medallion, DAY n, and the day's gold with its icon
            float pw = _kitDayPanel.width, ph = _kitDayPanel.height;
            float wellW = pw / KitDayCount, wellH = ph;
            _kitWellW = wellW;
            GameObject well = new GameObject($"LoginWell_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
            well.transform.SetParent(nodes, false);
            PlaceLocal((RectTransform)well.transform, i * wellW, 0f, wellW, wellH, pw, ph);
            Image hit = well.GetComponent<Image>(); hit.color = new Color(1f, 1f, 1f, 0.004f); hit.raycastTarget = true;
            well.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            Button btn = well.GetComponent<Button>(); btn.targetGraphic = hit; btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(async () => { DailyLoginQuestClaimResult attempt = await DailyLoginQuestsOpenValues.TryClaimLoginAsync(i); if (_canvasObj != null) { ClaimFromButton(attempt, true); UiMotionKit.FlyToWallet(_canvasObj.transform, new Vector2(760f, 460f), RewardFxMoment.ChestOpen); } });      // MT-24: server time authority
            _loginWellButtons[i] = btn;

            float cardW = KitMedalW, cardH = cardW * 294f / 286f; // 124 px medallions leave room for the amount plate, the gem line and DAY n above the chest caption (y 494)
            float textX = 20f + cardW + 8f, textW = wellW - textX - 4f;
            _kitDayTexts[i] = AddSlotText(well.transform, "DayIndex", StringTable.T("dailyloginquestspresenter_kit.day", "DAY") + " " + (_kitFirstDay + i + 1), textX, 22f, textW, 28f, wellW, wellH, true);
            _kitDayTexts[i].enabled = true; _kitDayTexts[i].alignment = TextAnchor.MiddleCenter; PlaceLocal(_kitDayTexts[i].rectTransform, 0f, KitDayY, wellW, 24f, wellW, wellH); Smaller(_kitDayTexts[i], 20); _kitDayTexts[i].transform.SetAsLastSibling(); _kitDayTexts[i].color = new Color(0.93f, 0.88f, 0.74f);      // CR-282 / CR-609: DAY n under the medallion; it was the dark ink of the old parchment, invisible on the navy panel (ivory now, gold on today)
            var plateGo = new GameObject("DayNamePlate", typeof(RectTransform), typeof(Image)); plateGo.transform.SetParent(well.transform, false);
            PlaceLocal((RectTransform)plateGo.transform, (wellW - 132f) * 0.5f, KitCardY + cardH - 14f, 132f, 132f * 165f / 491f + 12f, wellW, wellH);
            Image plateImg = plateGo.GetComponent<Image>(); plateImg.sprite = UtilitySprite("DL_Plate_Pill_Long"); plateImg.type = Image.Type.Sliced; plateImg.pixelsPerUnitMultiplier = Mathf.Max(1f, 100f / 132f, 80f / Mathf.Max(1f, 132f * 165f / 491f + 12f)); plateImg.raycastTarget = false; plateImg.preserveAspect = false;
            GameObject card = new GameObject("DayCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(well.transform, false);
            PlaceLocal((RectTransform)card.transform, (wellW - cardW) * 0.5f, KitCardY, cardW, cardH, wellW, wellH);      // CR-183.1b: the medallion straddles the header band and the parchment top edge
            _kitCardImages[i] = card.GetComponent<Image>(); _kitCardImages[i].raycastTarget = false; _kitCardImages[i].preserveAspect = true;
            _kitWellH = wellH;
            _kitIconImages[i] = AddFrac(card.transform, "DayIcon", 0.18f, 0.16f, 0.82f, 0.80f);
            Image check = AddFrac(card.transform, "DayCheck", 0.58f, 0.52f, 0.94f, 0.88f);      // CR-282: a check badge over the icon, not instead of it
            check.sprite = UtilitySprite("DL_Pill_Gold"); check.enabled = false; _kitCheckImages[i] = check;
                UiMotionKit.AddPopIn(check.gameObject);
            // the state line (TODAY / LOCKED / CLAIMED) is carried by the medallion art; its text stays as a hidden read-back
            _kitStateTexts[i] = AddSlotText(well.transform, "State", string.Empty, wellW * 0.06f, wellH * 0.06f, wellW * 0.88f, 34f, wellW, wellH, true);
            _kitStateTexts[i].fontSize = 22; _kitStateTexts[i].resizeTextForBestFit = true; _kitStateTexts[i].resizeTextMinSize = 22; _kitStateTexts[i].resizeTextMaxSize = 22;
            _kitStateTexts[i].enabled = false;
            CurrencyKind[] kinds = { CurrencyKind.Gold, CurrencyKind.Materials, CurrencyKind.Stamina, CurrencyKind.Gems };
            _kitRewardIcons[i] = new Image[kinds.Length]; _kitRewardTexts[i] = new Text[kinds.Length];
            for (int k = 0; k < kinds.Length; k++)
            {
                var io = new GameObject("RewardIcon_" + kinds[k], typeof(RectTransform), typeof(Image));
                io.transform.SetParent(well.transform, false);
                PlaceLocal((RectTransform)io.transform, wellW * 0.5f - 58f, KitRewardY - 12f, 56f, 56f, wellW, wellH);
                Image ii = io.GetComponent<Image>(); ii.sprite = CurrencyIcons.Get(kinds[k], 64f); ii.preserveAspect = true; ii.raycastTarget = false; ii.enabled = ii.sprite != null;
                Text tx = AddSlotText(well.transform, k == 0 ? "RewardAmount" : "RewardAmount_" + kinds[k], string.Empty, wellW * 0.5f + 4f, KitRewardY - 3f, 54f, 40f, wellW, wellH, true);
                Smaller(tx, 24); tx.alignment = TextAnchor.MiddleCenter;
                _kitRewardIcons[i][k] = ii; _kitRewardTexts[i][k] = tx;
                if (k > 0) { io.SetActive(false); tx.gameObject.SetActive(false); }      // secondary rewards are enabled by RefreshKitDays when the service supplies them
            }
            _loginRewardTexts[i] = _kitRewardTexts[i][0];
        }

        /// <summary>The icon of a day's reward from existing pieces: the currency icons, the Progress medallion star for Pass XP, the wooden supply chest.</summary>
        /// <summary>CR-288: a clearly different colour per reward type (same ring): warm yellow gold, steel blue-grey materials, green stamina, violet Pass XP, the chest keeps its own brown.</summary>
        private static Color DayTint(DailyLoginQuestsService.LoginRewardKind kind)
        {
            switch (kind)
            {
                case DailyLoginQuestsService.LoginRewardKind.Materials: return new Color(0.62f, 0.78f, 1f, 1f);
                case DailyLoginQuestsService.LoginRewardKind.Stamina: return new Color(0.45f, 1f, 0.55f, 1f);
                case DailyLoginQuestsService.LoginRewardKind.PassXp: return new Color(0.78f, 0.5f, 1f, 1f);
                case DailyLoginQuestsService.LoginRewardKind.Chest: return Color.white;
                default: return new Color(1f, 0.82f, 0.2f, 1f);
            }
        }

        private static Sprite DaySprite(DailyLoginQuestsService.LoginRewardKind kind)
        {
            switch (kind)
            {
                case DailyLoginQuestsService.LoginRewardKind.Materials: return CurrencyIcons.Get(CurrencyKind.Materials, 64f);
                case DailyLoginQuestsService.LoginRewardKind.Stamina: return CurrencyIcons.Get(CurrencyKind.Stamina, 64f);
                case DailyLoginQuestsService.LoginRewardKind.PassXp: return Resources.Load<Sprite>("UI/BattlePass3DV1/pieces/Badge_XP") ?? Resources.Load<Sprite>("UI/AcademyResearch3DV1/pieces/Star_Accent_Gold_Small");
                case DailyLoginQuestsService.LoginRewardKind.Chest: return Resources.Load<Sprite>("UI/Shop3DV1/pieces/Chest_Featured_Wood") ?? Resources.Load<Sprite>("UI/Shop3DV1/pieces/Chest_Featured_GoldBig");
                default: return CurrencyIcons.Get(CurrencyKind.Gold, 64f);
            }
        }

        private static readonly System.Collections.Generic.HashSet<int> MissingRewardSpriteDays = new System.Collections.Generic.HashSet<int>();

        private static Sprite RewardSprite(DailyLoginQuestsService.LoginRewardKind kind, int day)
        {
            Sprite sprite = DaySprite(kind);
            if (sprite == null && MissingRewardSpriteDays.Add(day))
                Debug.LogWarning("[WH-350] missing reward sprite day " + (day + 1));
            return sprite;
        }

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> CutOuts = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>An existing Icons3D sprite with its baked light background removed (Icon_Locked ships on an opaque off-white square): the near-white pixels connected to the border become transparent; the asset file is not touched.</summary>
        private static Sprite CutOut(string path)
        {
            if (CutOuts.TryGetValue(path, out Sprite cached) && cached != null) return cached;
            Sprite src = Resources.Load<Sprite>(path);
            if (src == null) return null;
            Texture2D tex = src.texture;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tex, rt);
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); copy.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            Color32[] px = copy.GetPixels32(); int w = copy.width, h = copy.height;
            var seen = new bool[px.Length]; var stack = new System.Collections.Generic.Stack<int>();
            void Seed(int x, int y) { int i = y * w + x; if (!seen[i]) { seen[i] = true; stack.Push(i); } }
            for (int x = 0; x < w; x++) { Seed(x, 0); Seed(x, h - 1); }
            for (int y = 0; y < h; y++) { Seed(0, y); Seed(w - 1, y); }
            while (stack.Count > 0)
            {
                int i = stack.Pop(); Color32 c = px[i];
                if (c.a != 0 && !(c.r > 225 && c.g > 225 && c.b > 225)) continue; // the badge itself stops the fill
                px[i].a = 0;
                int x = i % w, y = i / w;
                if (x > 0) Seed(x - 1, y); if (x < w - 1) Seed(x + 1, y); if (y > 0) Seed(x, y - 1); if (y < h - 1) Seed(x, y + 1);
            }
            copy.SetPixels32(px); copy.Apply();
            Sprite s = Sprite.Create(copy, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            s.name = src.name + "_cut";
            CutOuts[path] = s;
            return s;
        }

        /// <summary>WH-70: a small label that stays inside its card width (best-fit 16-<paramref name="max"/> px, wrapped, never edge to edge).</summary>
        private static void Smaller(Text t, int max)
        {
            if (t.GetComponent<CinzelScreenSkin.SmallTextFloor>() == null) t.gameObject.AddComponent<CinzelScreenSkin.SmallTextFloor>().Min = 16; // the screen skin raises text to 22 px unless a text carries this marker
            t.fontSize = max; t.resizeTextForBestFit = false;      // a fixed small size: one line, centred in its box, never truncated away (a Truncate box shorter than the line hides the text)
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static Image AddFrac(Transform parent, string name, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero;
            Image im = go.GetComponent<Image>(); im.preserveAspect = true; im.raycastTarget = false;
            return im;
        }

        /// <summary>A text placed in px from the top-left of its parent (centred, never stretched).</summary>
        private static Text AddSlotText(Transform parent, string name, string content, float x, float y, float w, float h, float pw, float ph, bool bold)
        {
            Text t = PassKit.Label(parent, name, content, Px(0f, 0f, 0f, 0f), 22, TextAnchor.MiddleCenter, bold);
            PlaceLocal(t.rectTransform, x, y, w, h, pw, ph);
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>Re-evaluates every day card from the profile: claimed (before the running index), today (the index, while today's login is open) or locked.</summary>
        private void RefreshKitDays(PlayerProfile profile, System.DateTime utc)
        {
            if (!KitBound) return;
            int idx = profile != null ? Mathf.Max(0, profile.loginStreakIndex) : 0;
            bool claimedToday = DailyLoginQuestsService.IsLoginClaimedToday(profile, utc);
            for (int i = 0; i < KitDayCount; i++)
            {
                int day = _kitFirstDay + i;
                bool claimed = day < idx;
                bool today = day == idx && !claimedToday;
                int tierOfDay = day % DailyLoginQuestsService.LoginWellCount;
                bool last = tierOfDay == DailyLoginQuestsService.LoginWellCount - 1; // the cycle's last day wears the laurel frame and the chest
                // WH-69: DailyLogin3DV1 frames (they carry no icon); the reward icon is an existing asset: CurrencyIcons gold, a ShopV2 chest on the last day; claimed = the blank claimed frame, the icon dimmed, the gold check on top
                string frame = claimed ? (i % 2 == 0 ? "DL_Day_Card_Claimed_1" : "DL_Day_Card_Claimed_2") : today ? "DL_Day_Card_Today" : last ? "DL_Day_Card_Final" : (i % 2 == 0 ? "DL_Day_Card_Normal_1" : "DL_Day_Card_Normal_2");
                Sprite cs = UtilitySprite(frame);
                _kitCardImages[i].sprite = cs;
                _kitCardImages[i].color = cs != null ? new Color(0.16f, 0.20f, 0.30f, 1f) : new Color(1f, 1f, 1f, 0f); // one treatment for every day card state
                if (!claimed && !today) { Sprite bright = UtilitySprite(i % 2 == 0 ? "DL_Day_Card_Locked_1" : "DL_Day_Card_Locked_2"); if (bright != null) { _kitCardImages[i].sprite = bright; cs = bright; } }
                if (cs != null) { RectTransform cr = _kitCardImages[i].rectTransform; float cw2 = KitMedalW, ch2 = cw2 * cs.rect.height / cs.rect.width; PlaceLocal(cr, (_kitWellW - cw2) * 0.5f, KitCardY, cw2, ch2, _kitWellW, _kitWellH); }
                if (_kitCheckImages[i] != null) { _kitCheckImages[i].enabled = claimed; }
                DailyLoginQuestsService.LoginDayReward dayReward = DailyLoginQuestsService.LoginDay(day);
                Sprite gl = RewardSprite(dayReward.Kind, day);
                if (_kitIconImages[i] != null) { _kitIconImages[i].sprite = gl; _kitIconImages[i].enabled = gl != null; _kitIconImages[i].color = Color.white; }
                _kitStateTexts[i].text = claimed ? string.Empty : today ? StringTable.T("dailyloginquestspresenter_kit.today", "TODAY") : StringTable.T("dailyloginquestspresenter_kit.locked", "LOCKED");
                _kitStateTexts[i].color = today ? new Color(1f, 0.93f, 0.7f) : Color.white;
                // CR-609: the empty plate in the lower part of a claimed / today medallion carries CLAIMED / TODAY; DAY n under it is gold on today
                if (_kitDayTexts[i] != null) _kitDayTexts[i].color = today ? new Color(1f, 0.86f, 0.4f) : new Color(0.93f, 0.88f, 0.74f);
                // CR-612: on the medallion's own green / blue bottom bar (about 69-92 percent of the drawn medallion's height, 110 x 28 px), one line
                { float mcw = KitMedalW, mch = cs != null ? mcw * cs.rect.height / cs.rect.width : mcw * 294f / 286f; PlaceLocal(_kitStateTexts[i].rectTransform, (_kitWellW - mcw) * 0.5f + mcw * 0.02f, KitCardY + mch * 0.71f, mcw * 0.96f, mch * 0.20f, _kitWellW, _kitWellH); }
                if (_kitDayTexts[i] != null) _kitDayTexts[i].transform.SetAsLastSibling();      // the day label stood under the later-created medallion and plate
                _kitStateTexts[i].text = claimed ? StringTable.T("dailyloginquestspresenter_kit.claimed", "CLAIMED") : today ? StringTable.T("dailyloginquestspresenter_kit.today", "TODAY") : string.Empty;
                _kitStateTexts[i].enabled = claimed || today; _kitStateTexts[i].alignment = TextAnchor.MiddleCenter; _kitStateTexts[i].resizeTextForBestFit = true; _kitStateTexts[i].resizeTextMinSize = 18; _kitStateTexts[i].resizeTextMaxSize = 20; _kitStateTexts[i].fontSize = 20; _kitStateTexts[i].horizontalOverflow = HorizontalWrapMode.Overflow; _kitStateTexts[i].verticalOverflow = VerticalWrapMode.Overflow;      // CR-652: the label is fitted (18-20 px) inside a 96 percent wide field of the medallion bar instead of a fixed 15 px in 80 percent      // CR-612: one line (Wrap broke CLAIMED into CLAIME / D) _kitStateTexts[i].transform.SetAsLastSibling();
                
                // CR-287: each day shows its ONE reward: the day's icon and amount on the plate (the chest lists its three amounts)
                string amountText = dayReward.Kind == DailyLoginQuestsService.LoginRewardKind.Chest ? "x3"
                    : (dayReward.Gold + dayReward.Materials + dayReward.Stamina + dayReward.PassXp).ToString();
                for (int k = 0; k < _kitRewardTexts[i].Length; k++)
                {
                    bool gemsOn = dayReward.Gems + DailyLoginQuestsService.GemBonusForStreakDay(day + 1) > 0;
                    bool main = k == 0 || (k == 3 && gemsOn);
                    _kitRewardTexts[i][k].gameObject.SetActive(main); _kitRewardIcons[i][k].gameObject.SetActive(main);
                    if (!main) continue;
                    if (k == 0 || k == 3)
                    {   // CR-840 (P840): when a day pays two things (its reward and the gem bonus) the two pairs stand side by side; they were drawn on the same spot, so the numbers read double-struck ("155")
                        float cx = _kitWellW * 0.5f, off = gemsOn ? (k == 0 ? -52f : 52f) : 0f;
                        if (gemsOn) { PlaceLocal(_kitRewardIcons[i][k].rectTransform, cx + off - 46f, KitRewardY - 8f, 44f, 44f, _kitWellW, _kitWellH); PlaceLocal(_kitRewardTexts[i][k].rectTransform, cx + off - 2f, KitRewardY - 3f, 52f, 40f, _kitWellW, _kitWellH); }
                        else { PlaceLocal(_kitRewardIcons[i][k].rectTransform, cx - 58f, KitRewardY - 12f, 56f, 56f, _kitWellW, _kitWellH); PlaceLocal(_kitRewardTexts[i][k].rectTransform, cx + 4f, KitRewardY - 3f, 54f, 40f, _kitWellW, _kitWellH); }
                    }
                    if (k == 3)
                    {
                        float refreshCardH = KitMedalW * 294f / 286f;
                        _kitRewardTexts[i][k].text = "+" + (dayReward.Gems + DailyLoginQuestsService.GemBonusForStreakDay(day + 1));
                        _kitRewardIcons[i][k].sprite = Resources.Load<Sprite>("UI/CurrencyIcons/CI_Gems_32") ?? Resources.Load<Sprite>("UI/CurrencyIcons/CI_Gems_64");
                        if (_kitRewardIcons[i][k].sprite == null && MissingRewardSpriteDays.Add(day)) Debug.LogWarning("[WH-350] missing reward sprite day " + (day + 1));
                    }
                    else
                    {
                        _kitRewardTexts[i][k].text = amountText; _kitRewardIcons[i][k].sprite = gl; _kitRewardIcons[i][k].enabled = gl != null;
                    }
                    _kitRewardTexts[i][k].color = Color.white; _kitRewardIcons[i][k].color = Color.white;
                }
                // Only today's card claims; the rest are display.
                bool live = today;
                _loginWellButtons[i].interactable = live; PresentationControlState.SetDimmed(_loginWellButtons[i].gameObject, false);      // CR-183.1b: a locked day is never dimmed to near-black
                if (_loginWellButtons[i].targetGraphic != null) _loginWellButtons[i].targetGraphic.raycastTarget = live;
            }
            if (_kitClaimLoginButton != null)
            {
                PresentationControlState.Apply(_kitClaimLoginButton, !claimedToday);
                _kitClaimLoginText.text = claimedToday ? StringTable.T("dailyloginquestspresenter_kit.claimed", "CLAIMED") : StringTable.T("dailyloginquestspresenter_kit.claim", "CLAIM");
            }
        }

        private void BuildKitQuests(Transform root)
        {
            GameObject panel = new GameObject("DailyQuestsPanel", typeof(RectTransform));
            panel.transform.SetParent(root, false);
            UISharedFoundation.StretchFull((RectTransform)panel.transform);
            int n = DailyLoginQuestsOpenValues.DailyQuestSlots;
            _questGoButtons = new Button[n];
            _questClaimIdle = new Text[n]; _questCopyTexts = new Text[n]; _questProgressTexts = new Text[n]; _questProgressFills = new RectTransform[n]; _questClaimButtons = new Button[n];
            Rect body = new Rect(88f, 468f, 1744f, 540f);      // CR-603: below the medallion row, 24 px inside the panel
            float rowsTop = body.y, colW = body.width, rowH = (body.height - 12f * (n - 1)) / n;
            PlayerProfile qprofile = SaveManager.SaveData;
            for (int i = 0; i < n; i++)
            {
                int quest = i;
                float x = body.x, y = rowsTop + i * (rowH + 12f);
                GameObject row = new GameObject($"QuestRow_{i}", typeof(RectTransform));
                row.transform.SetParent(panel.transform, false);
                DeckShellKit.Place((RectTransform)row.transform, Px(x, y, colW, rowH));
                Image plate = UtilityPieceKit.Add(row.transform, "Plate", "Events", "EV_Plate_Long", 0f, 0f, colW, rowH);
                plate.type = Image.Type.Sliced; plate.preserveAspect = false;
                plate.color = new Color(0.16f, 0.20f, 0.30f, 1f); // style B: dark navy treatment for the baked-blue row plate
                UISharedFoundation.StretchFull(plate.rectTransform);
                plate.type = Image.Type.Sliced; plate.pixelsPerUnitMultiplier = 187f / rowH; plate.preserveAspect = false;
                float rs = rowH / 187f, rw = colW;
                // a field of the native 703x187 piece, mapped through the 3-slice: the caps keep their size, the middle stretches
                PlateField Slice(string name)
                {
                    PlateField f = PlateTextField.Load("Row_Quest_Blank_Normal", name, "UI/plate_text_fields_dailylogin3dv1");
                    float Map(float fx) { float nx = fx * 703f; if (nx <= 222f) return nx * rs; if (nx >= 491f) return rw - (703f - nx) * rs; return Mathf.Lerp(222f * rs, rw - 212f * rs, (nx - 222f) / (491f - 222f)); }
                    return new PlateField(Map(f.x0) / rw, f.y0, Map(f.x1) / rw, f.y1);
                }
                PlateField fIcon = Slice("quest_icon"), fContent = Slice("title"), fTrack = Slice("bar_track"), fReward = Slice("reward_ring");      // CR-603: kept for reference; the row is placed in explicit px below

                // the quest glyph in the round well (an Icons3D piece, light background cut out)
                var gi0 = new GameObject("QuestIcon", typeof(RectTransform), typeof(Image)); gi0.transform.SetParent(row.transform, false);
                SetRowRect((RectTransform)gi0.transform, rw, rowH, 40f, (rowH - 96f) * 0.5f, 96f, 96f);      // CR-603
                Image qi = gi0.GetComponent<Image>();
                DailyLoginQuestDefinition qdef = DailyLoginQuestsService.GetQuest(qprofile, i, System.DateTime.UtcNow);
                qi.sprite = EmpireSpriteLoader.Load(QuestIconResourceForTests(qdef != null ? qdef.Kind : DailyLoginQuestKind.PlayMatches));
                qi.preserveAspect = true; qi.raycastTarget = false; qi.enabled = qi.sprite != null;

                _questCopyTexts[i] = PassKit.Label(row.transform, "QuestCopy", qdef != null ? qdef.Title : StringTable.F("dailyloginquestspresenter_kit.quest_n", "Quest {0}", i + 1), Px(0f, 0f, 0f, 0f), 26, TextAnchor.MiddleLeft, true, new Color(0.95f, 0.90f, 0.78f));
                float barX = 220f, barW = rw - 470f - barX; SetRowRect(_questCopyTexts[i].rectTransform, rw, rowH, barX, 24f, barW - 120f, 46f);
                _questCopyTexts[i].resizeTextForBestFit = false; _questCopyTexts[i].fontSize = 26; _questCopyTexts[i].color = new Color(0.95f, 0.90f, 0.78f); _questCopyTexts[i].alignment = TextAnchor.MiddleLeft;
                _questCopyTexts[i].horizontalOverflow = HorizontalWrapMode.Overflow; _questCopyTexts[i].verticalOverflow = VerticalWrapMode.Overflow;      // CR-603: a Truncate box shorter than the line made the title vanish

                GameObject progress = new GameObject("ProgressBar", typeof(RectTransform), typeof(Image));
                progress.transform.SetParent(row.transform, false);
                SetRowRect((RectTransform)progress.transform, rw, rowH, barX, 104f, barW, 34f);
                progress.AddComponent<RectMask2D>();
                Image trackImg = progress.GetComponent<Image>(); trackImg.sprite = UtilitySprite("DL_Bar_Track"); trackImg.type = Image.Type.Sliced; trackImg.preserveAspect = false; trackImg.raycastTarget = false;
                if (trackImg.sprite == null) trackImg.color = new Color(0.06f, 0.08f, 0.10f, 0.85f);
                GameObject fill = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
                fill.transform.SetParent(progress.transform, false);
                Image fillImg = fill.GetComponent<Image>(); fillImg.sprite = UtilitySprite("DL_Bar_Progress"); fillImg.type = Image.Type.Sliced; fillImg.preserveAspect = false; fillImg.raycastTarget = false;
                if (fillImg.sprite == null) fillImg.color = new Color(0.2f, 0.65f, 0.38f, 0.95f);
                _questProgressFills[i] = (RectTransform)fill.transform;
                SetNorm(_questProgressFills[i], 0f, 0f, 0f, 1f);

                _questProgressTexts[i] = PassKit.Label(row.transform, "ProgressCopy", "0 / 1", Px(0f, 0f, 0f, 0f), 18, TextAnchor.MiddleCenter, true, Color.white);
                SetRowRect(_questProgressTexts[i].rectTransform, rw, rowH, barX + barW - 116f, 24f, 116f, 46f);
                Smaller(_questProgressTexts[i], 24); _questProgressTexts[i].alignment = TextAnchor.MiddleRight;

                // CR-292: the subtitle line: what the quest pays (the real grants), right of the title and clear of GO
                Text sub = PassKit.Label(row.transform, "QuestSubtitle", QuestRewardContents(), Px(0f, 0f, 0f, 0f), 22, TextAnchor.MiddleRight, false, new Color(0.30f, 0.20f, 0.10f));
                SetFieldRect(sub.rectTransform, new PlateField(0.42f, fContent.y0 - 0.02f, (rw - 330f) / rw, fContent.y1 - 0.02f)); sub.verticalOverflow = VerticalWrapMode.Overflow;
                sub.gameObject.SetActive(false);

                // the reward ring: the gold icon; the three rewards (gold / materials / stamina) line up under the track
                var ri = new GameObject("RewardRing", typeof(RectTransform), typeof(Image)); ri.transform.SetParent(row.transform, false);
                bool gemOn = DailyLoginQuestsService.QuestGems > 0; float goldCx = rw - (gemOn ? 190f : 130f), gemCx = rw - 90f; SetRowRect((RectTransform)ri.transform, rw, rowH, goldCx - 28f, rowH * 0.5f - 48f, 56f, 56f);
                Image rim = ri.GetComponent<Image>(); rim.sprite = CurrencyIcons.Get(CurrencyKind.Gold, 64f); rim.preserveAspect = true; rim.raycastTarget = false; rim.enabled = rim.sprite != null;
                Text amt = PassKit.Label(row.transform, "RewardAmount", "+" + DailyLoginQuestsService.QuestGold, Px(0f, 0f, 0f, 0f), 24, TextAnchor.MiddleCenter, true, new Color(1f, 0.93f, 0.7f));
                SetRowRect(amt.rectTransform, rw, rowH, goldCx - 45f, rowH * 0.5f + 6f, 90f, 36f); amt.verticalOverflow = VerticalWrapMode.Overflow; amt.resizeTextForBestFit = false; amt.fontSize = 24; amt.color = new Color(1f, 0.93f, 0.7f);
                GameObject gemReward = new GameObject("GemReward", typeof(RectTransform), typeof(Image)); gemReward.transform.SetParent(row.transform, false);
                SetRowRect((RectTransform)gemReward.transform, rw, rowH, gemCx - 28f, rowH * 0.5f - 48f, 56f, 56f); gemReward.SetActive(gemOn);
                Image gemRewardImage = gemReward.GetComponent<Image>(); gemRewardImage.sprite = Resources.Load<Sprite>("UI/CurrencyIcons/CI_Gems_64") ?? Resources.Load<Sprite>("UI/CurrencyIcons/CI_Gems_32"); gemRewardImage.preserveAspect = true; gemRewardImage.raycastTarget = false; gemRewardImage.enabled = gemRewardImage.sprite != null;
                Text gemAmount = PassKit.Label(row.transform, "GemRewardAmount", "+" + DailyLoginQuestsService.QuestGems, Px(0f, 0f, 0f, 0f), 22, TextAnchor.MiddleLeft, true, new Color(0.22f, 0.13f, 0.06f));
                SetRowRect(gemAmount.rectTransform, rw, rowH, gemCx - 45f, rowH * 0.5f + 6f, 90f, 36f); gemAmount.verticalOverflow = VerticalWrapMode.Overflow; gemAmount.resizeTextForBestFit = false; gemAmount.fontSize = 24; gemAmount.alignment = TextAnchor.MiddleCenter; gemAmount.color = new Color(1f, 0.93f, 0.7f); gemAmount.gameObject.SetActive(gemOn);

                // the rows have no button well: GO / CLAIM stand at the row's right edge (Button_Go_*, Button_Claim_Gold; the grey CLAIM piece when idle)
                PlateField btnBox = new PlateField((rw - 420f) / rw, (rowH - 64f) * 0.5f / rowH, (rw - 260f) / rw, 1f - (rowH - 64f) * 0.5f / rowH);      // CR-603: GO / CLAIM, 160 x 64, left of the rewards
                GameObject claim = new GameObject("Btn_Claim", typeof(RectTransform), typeof(Image), typeof(Button));
                claim.transform.SetParent(row.transform, false);
                SetFieldRect((RectTransform)claim.transform, btnBox);
                Image cimg = claim.GetComponent<Image>();
                cimg.sprite = UtilitySprite("DL_Button_Gold_Normal"); cimg.type = Image.Type.Sliced; cimg.preserveAspect = false; cimg.color = cimg.sprite != null ? Color.white : new Color(0.1f, 0.4f, 0.2f, 1f);
                Button cb = claim.GetComponent<Button>(); cb.targetGraphic = cimg; cb.transition = Selectable.Transition.None;
                _questClaimButtons[i] = cb; TouchTarget.Expand(cb);      // CR-516: 88 px hit area (the 160 x 64 art stays)
                cb.onClick.AddListener(() => { ClaimFromButton(DailyLoginQuestsOpenValues.TryClaimQuest(quest)); UiMotionKit.FlyToWallet(_canvasObj.transform, new Vector2(1180f, rowsTop + quest * (rowH + 8f)), RewardFxMoment.ChestOpen); });
                GameObject go = new GameObject("Btn_Go", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(row.transform, false);
                SetFieldRect((RectTransform)go.transform, btnBox);
                Image gi = go.GetComponent<Image>();
                gi.sprite = UtilityPieceKit.Get("Events", "EV_Button_Gold"); gi.type = Image.Type.Sliced; gi.preserveAspect = false; gi.raycastTarget = true;
                if (gi.sprite == null) gi.color = new Color(0.66f, 0.43f, 0.1f, 0.95f);
                Button gb = go.GetComponent<Button>(); gb.targetGraphic = gi; gb.transition = Selectable.Transition.SpriteSwap;
                gb.spriteState = new SpriteState { pressedSprite = UtilityPieceKit.Get("Events", "EV_Button_GoldGlow"), disabledSprite = UtilityPieceKit.Get("Events", "EV_Button_Grey"), highlightedSprite = gi.sprite, selectedSprite = gi.sprite };
                gb.onClick.AddListener(() => { System.Action goCampaign = _onGoCampaign; TeardownUI(); goCampaign?.Invoke(); });
                Text gt = PassKit.Label(go.transform, "Text", StringTable.T("dailyloginquestspresenter_kit.go", "GO"), Px(0f, 0f, 0f, 0f), 24, TextAnchor.MiddleCenter, true, new Color(1f, 0.97f, 0.86f));      // CR-776 (P776): light text with a dark outline: the dark text of CR-752 was unreadable on the (darker) button the player sees
                UISharedFoundation.StretchFull(gt.rectTransform); gt.alignment = TextAnchor.MiddleCenter; gt.verticalOverflow = VerticalWrapMode.Overflow;
                var goOutline = gt.gameObject.AddComponent<Outline>(); goOutline.effectColor = new Color(0.12f, 0.06f, 0.01f, 0.95f); goOutline.effectDistance = new Vector2(2f, -2f);      // CR-776: the dark outline that carries the light text on the gold button
                _questGoButtons[i] = gb; TouchTarget.Expand(gb);
                Text ct = PassKit.Label(claim.transform, "Text", StringTable.T("dailyloginquestspresenter_kit.claim", "CLAIM"), Px(0f, 0f, 0f, 0f), 24, TextAnchor.MiddleCenter, true, new Color(1f, 0.97f, 0.85f));
                UISharedFoundation.StretchFull(ct.rectTransform); ct.verticalOverflow = VerticalWrapMode.Overflow;
                // idle: the grey claim piece with its grey label (CLAIM, or CLAIMED once taken)
                Text idle = PassKit.Label(row.transform, "ClaimIdleLabel", StringTable.T("dailyloginquestspresenter_kit.claim", "CLAIM"), Px(0f, 0f, 0f, 0f), 22, TextAnchor.MiddleCenter, true, new Color(0.78f, 0.78f, 0.8f));
                SetFieldRect(idle.rectTransform, btnBox); idle.verticalOverflow = VerticalWrapMode.Overflow;
                GameObject idleGo = new GameObject("ClaimIdle", typeof(RectTransform), typeof(Image)); idleGo.transform.SetParent(idle.transform, false);      // the grey piece is the label's child: it shows and hides with it
                UISharedFoundation.StretchFull((RectTransform)idleGo.transform); idleGo.transform.SetAsFirstSibling();
                Image idleImg = idleGo.GetComponent<Image>(); idleImg.sprite = UtilityPieceKit.Get("Events", "EV_Button_Grey"); idleImg.type = Image.Type.Sliced; idleImg.preserveAspect = false; idleImg.raycastTarget = false;
                if (idleImg.sprite != null) idleImg.pixelsPerUnitMultiplier = 3f;
                _questClaimIdle[i] = idle;
                idleGo.transform.SetSiblingIndex(go.transform.GetSiblingIndex());
            }
            UiMotionKit.AddPress(panel.transform);
            UiMotionKit.AddGlowToButtons(panel.transform);
        }

        private static void AddQuestRewardStrip(Transform row, int slot, CurrencyKind kind, int amount, PlateField track)
        {
            // under the progress track: icon + "+amount", three groups side by side
            float gx = track.x0 + slot * ((track.x1 - track.x0) / 3f), gw = (track.x1 - track.x0) / 3f;
            GameObject icon = new GameObject("RewardIcon_" + kind, typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(row, false);
            SetFieldRect((RectTransform)icon.transform, new PlateField(gx, track.y1 + 0.05f, gx + 0.026f, track.y1 + 0.30f));
            Image ii = icon.GetComponent<Image>();
            ii.sprite = CurrencyIcons.Get(kind, 32f); ii.preserveAspect = true; ii.raycastTarget = false;
            if (ii.sprite == null) ii.color = new Color(1f, 1f, 1f, 0f);
            Text t = PassKit.Label(row, "RewardAmount_" + kind, "+" + amount, Px(0f, 0f, 0f, 0f), 20, TextAnchor.MiddleLeft, true, new Color(0.22f, 0.13f, 0.06f));
            SetFieldRect(t.rectTransform, new PlateField(gx + 0.03f, track.y1 + 0.03f, gx + gw, track.y1 + 0.32f));
            Smaller(t, 20); t.alignment = TextAnchor.MiddleLeft;
        }

        private static void AddQuestReward(Transform row, int slot, CurrencyKind kind, int amount)
        {
            // WH-70: each reward sits in its own measured well of the row plate: the icon in the upper half, the number under it, both inside the well
            PlateField w = PlateTextField.Load("QS_QuestRow_Plate_Full", "reward_well_" + (slot + 1), QuestsFields);
            float h = w.y1 - w.y0, wd = w.x1 - w.x0;
            GameObject icon = new GameObject("RewardIcon_" + kind, typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(row, false);
            SetFieldRect((RectTransform)icon.transform, new PlateField(w.x0 + wd * 0.18f, w.y0 + h * 0.04f, w.x1 - wd * 0.18f, w.y0 + h * 0.52f));
            Image ii = icon.GetComponent<Image>();
            ii.sprite = CurrencyIcons.Get(kind, 32f); ii.preserveAspect = true; ii.raycastTarget = false;
            if (ii.sprite == null) ii.color = new Color(1f, 1f, 1f, 0f);
            Text t = PassKit.Label(row, "RewardAmount_" + kind, "+" + amount, Px(0f, 0f, 0f, 0f), 20, TextAnchor.MiddleCenter, true);
            SetFieldRect(t.rectTransform, new PlateField(w.x0, w.y0 + h * 0.52f, w.x1, w.y1 - h * 0.02f));
            Smaller(t, 20);
        }

        /// <summary>A child rect given in px inside a parent of (<paramref name="pw"/> x <paramref name="ph"/>): anchors from the left / top.</summary>
        private static void SetRowRect(RectTransform r, float pw, float ph, float left, float top, float w, float h)
        {
            r.anchorMin = new Vector2(left / pw, 1f - (top + h) / ph);
            r.anchorMax = new Vector2((left + w) / pw, 1f - top / ph);
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        /// <summary>A plate field is a TOP-left fraction of its plate (the measured JSON); anchors are bottom-left, so y is flipped. (PlateTextField.Place read the field as bottom-left, which drew the quest title where the progress groove is.)</summary>
        private static void SetFieldRect(RectTransform r, PlateField field)
        {
            r.anchorMin = new Vector2(field.x0, 1f - field.y1);
            r.anchorMax = new Vector2(field.x1, 1f - field.y0);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        /// <summary>A label in a measured field of its parent plate (top-left fractions), best-fit down to 18 px, never stretched past the field.</summary>
        private static void PlaceField(Text label, PlateField field)
        {
            if (label == null) return;
            SetFieldRect(label.rectTransform, field);
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 18;
            label.resizeTextMaxSize = Mathf.Max(18, label.fontSize);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow; // WH-70: the small kit button wells are shorter than a line: a Truncate box hid GO / CLAIM
        }

        private static void SetLocalFieldRect(RectTransform r, PlateField field, float x0, float x1)
        {
            r.anchorMin = new Vector2(x0, field.y0);
            r.anchorMax = new Vector2(x1, field.y1);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
