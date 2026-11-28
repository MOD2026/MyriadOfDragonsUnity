using System.Collections.Generic;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-114: everything the takeover decision looks at (plain data, so the decision is testable).</summary>
    public struct EmpireHomeInputs
    {
        public bool BaseSceneFlag, HomeFlag, MapJson, BaseTexture, CastleTexture;
        public bool HomePresenterExists, HomeCanvasExists, HomeCanvasActive, EmpireBuilt;
        public int FailedOpens;
        public override string ToString() => "baseSceneFlag=" + BaseSceneFlag + " homeFlag=" + HomeFlag + " mapJson=" + MapJson + " baseTexture=" + BaseTexture + " castleTexture=" + CastleTexture +
            " homePresenter=" + HomePresenterExists + " homeCanvas=" + HomeCanvasExists + "/" + (HomeCanvasActive ? "active" : "inactive") + " empireBuilt=" + EmpireBuilt + " failedOpens=" + FailedOpens;
    }

    /// <summary>CR-114: the takeover decision, first failing condition wins. <c>Takeover</c> is true only for "open the Empire now". A "waiting" reason (Home not built yet, Home hidden behind another screen, the Empire already open) is not a failure.</summary>
    public static class EmpireHomeTakeover
    {
        public const int MaxFailedOpens = 3;
        public readonly struct Decision { public readonly bool Takeover; public readonly bool Waiting; public readonly string Reason; public Decision(bool t, bool w, string r) { Takeover = t; Waiting = w; Reason = r; } }

        public static Decision Decide(EmpireHomeInputs i)
        {
            if (!i.BaseSceneFlag) return new Decision(false, false, "baseScene flag off (Config/empire_flags.json, or not a demo build)");
            if (!i.HomeFlag) return new Decision(false, false, "homeIsEmpire flag off (Config/empire_flags.json)");
            if (!i.MapJson) return new Decision(false, false, "Config/empire_base_map.json missing or unreadable");
            if (!i.BaseTexture) return new Decision(false, false, "BareLandBase3D texture (and the BareLandBase fallback) missing from Resources");
            if (!i.CastleTexture) return new Decision(false, false, "BuildingsV2/Castle texture missing from Resources");
            if (i.FailedOpens >= MaxFailedOpens) return new Decision(false, false, "the Empire failed to open " + i.FailedOpens + " times: the old Home stays");
            if (!i.HomePresenterExists) return new Decision(false, true, "no HomePagePresenter yet (startup landing still up)");
            if (!i.HomeCanvasExists) return new Decision(false, true, "Home canvas not built yet");
            if (!i.HomeCanvasActive) return new Decision(false, true, "Home canvas hidden: another screen is open");
            if (i.EmpireBuilt) return new Decision(false, true, "the Empire is already open");
            return new Decision(true, false, "open the Empire as Home");
        }
    }

    /// <summary>
    /// CR-110 (D302 / D361): Home is the Empire. Flags in Config/empire_flags.json: "baseScene" (the bare-land scene) and "homeIsEmpire" (the Empire is the Home screen). The Home path only switches over when the
    /// bare-land scene's assets exist; otherwise the old Home stays (<see cref="EmpireHomeBoot"/> logs why).
    /// </summary>
    public static class EmpireHomeFlag
    {
        private static bool _homeMeasured, _homeOn;

        public static bool HomeFlagOn()
        {
            if (_homeMeasured) return _homeOn;
            _homeOn = ReadHomeFlag(); _homeMeasured = true; return _homeOn;
        }

        private static bool ReadHomeFlag()
        {
            TextAsset flags = Resources.Load<TextAsset>("Config/empire_flags");
            try
            {
                var root = EmpireJson.Obj(flags != null ? EmpireJson.Parse(flags.text) : null);
                if (root == null || !root.TryGetValue("homeIsEmpire", out object v)) return false;
                return v is bool b ? b : EmpireJson.Num(v) > 0f;
            }
            catch { return false; }
        }

        public static bool Active() => EmpireBaseSceneFlag.Inspect().Ready && HomeFlagOn();

        public static EmpireHomeInputs Gather(HomePagePresenter home, bool canvasExists, bool canvasActive, bool empireBuilt, int failedOpens)
        {
            EmpireBaseSceneStatus s = EmpireBaseSceneFlag.Inspect();
            return new EmpireHomeInputs
            {
                BaseSceneFlag = s.FlagOn, HomeFlag = HomeFlagOn(), MapJson = s.MapJson, BaseTexture = s.BaseTexture, CastleTexture = s.CastleTexture,
                HomePresenterExists = home != null, HomeCanvasExists = canvasExists, HomeCanvasActive = canvasActive, EmpireBuilt = empireBuilt, FailedOpens = failedOpens,
            };
        }
    }

    /// <summary>CR-110: every Home route still lives in HomePagePresenter (Metagame seat). The chrome reaches them by clicking the Home presenter's own, hidden hit buttons by name, so gating, the opener stack and Back all stay exactly as they are.</summary>
    public static class EmpireHomeRoutes
    {
        /// <summary>CR-361: the route's hidden Home hit button exists in this build (Chat / World Map are not in every build).</summary>
        public static bool Exists(string objectName)
        {
            HomePagePresenter home = HomePagePresenter.Primary;      // CR-598
            return home != null && FindDeep(home.transform, objectName) != null;
        }

        /// <summary>P2686: the Empire home draws WORLD MAP and CHAT from the release flags, not from whether the Home presenter happened to build its hidden route buttons first.</summary>
        public static bool WorldMapAllowed => MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.WorldMap) && (MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled);
        public static bool ChatAllowed => MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Chat) && MyriadOfDragons.UI.AgeGate.SocialAllowed && (MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled);

        public static bool Invoke(string objectName)
        {
            HomePagePresenter home = HomePagePresenter.Primary;      // CR-598
            if (home == null) return false;
            string gateStage = objectName == "Pillar_1_CARDS" && MyriadOfDragons.UI.GuidedTutorial.Ftue.IsLocked(MyriadOfDragons.UI.GuidedTutorial.Ftue.Feature.Cards) ? "1-1" : objectName == "HomeRail_Spells" && MyriadOfDragons.UI.GuidedTutorial.Ftue.IsLocked(MyriadOfDragons.UI.GuidedTutorial.Ftue.Feature.Spells) ? "1-2" : objectName == "HomeRail_Quests" && MyriadOfDragons.UI.GuidedTutorial.Ftue.IsLocked(MyriadOfDragons.UI.GuidedTutorial.Ftue.Feature.Quests) ? "1-3" : null;
            if (gateStage != null) { Debug.Log("[FTUE] route " + objectName + " refused: " + StringTable.F("ftue.locked", "Unlocks after Stage {0}", gateStage)); return false; }      // P461: a locked entry is never opened by any caller
            Transform t = FindDeep(home.transform, objectName);
            Button b = t != null ? t.GetComponent<Button>() : null;
            Debug.Log("[CR-596] click " + objectName + " -> " + (b == null ? "NO ROUTE BUTTON (not found on the Home presenter)" : "route button found, invoking"));
            if (b == null)
            {      // P2686: no hidden route button: the Home presenter still opens these two directly
                if (objectName == "HomeRail_WorldMap") { home.OpenWorldMap(); return true; }
                if (objectName == "HomeRail_Chat") { home.OpenChat(); return true; }
                return false;
            }
            b.onClick.Invoke();
            return true;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++) { Transform r = FindDeep(root.GetChild(i), name); if (r != null) return r; }
            return null;
        }
    }

    /// <summary>
    /// CR-110: the Home chrome drawn OVER the Empire scene, from the approved Home art that already exists (HomeV3 pills / identity frame / icons, the V7 rail, the Events badge cut from the approved Home art):
    /// identity top-left, the four currency pills, the Events badge, the left rail (Quests, [World Map, Guild in demo], Shop, Menu) and a bottom nav (Story, Cards, Vanguard, Build). Everything leaves the middle of the screen
    /// to the scene (the four-tile grid is gone). Taps go to the Home routes through <see cref="EmpireHomeRoutes"/>; BUILD toggles the build mode of the scene.
    /// </summary>
    public sealed class EmpireHomeChrome
    {
        public GameObject Root;
        private static int _lastSeenLevel = -1;       // CR-147: survives the Empire being rebuilt after a battle, so a win shows the level-up
        public static void ResetLevelSeenForTests() { _lastSeenLevel = -1; }
        private Text _staminaNext;
        private readonly Text[] _chatTicker = new Text[3];
        private Image _tickerPillImg;
        private Text _name, _level, _role, _gold, _gems, _stamina, _materials, _buildLabel, _questsCount;
        private Rect _profilePlate, _stripA; private Image _face; private string _faceKey; private GameObject _questsBadge;
        private static Sprite Piece(string name) => EmpireSpriteLoader.Load("UI/Home3DV1/pieces/" + name);
        private EmpireLivingSceneView _view;
        public int? GoldOverride;                         // the claim moment counts the gold pill up

        private static Sprite Load(string path) => path != null && path.StartsWith("UI/EmpireStatesKit/") ? EmpireBasePlates3D.LoadAny(path) : Resources.Load<Sprite>(path);      // CR-256

        private static void Px(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = new Vector2(x / 1920f, 1f - (y + h) / 1080f); r.anchorMax = new Vector2((x + w) / 1920f, 1f - y / 1080f);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private static Image Img(Transform parent, string name, Sprite s, Rect canvasRect, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Px((RectTransform)go.transform, canvasRect.x, canvasRect.y, canvasRect.width, canvasRect.height);
            Image im = go.GetComponent<Image>(); im.sprite = s; im.preserveAspect = true; im.raycastTarget = raycast; im.enabled = s != null;
            return im;
        }

        private static Text Txt(Transform parent, string name, Font font, int size, Rect canvasRect, TextAnchor anchor, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Px((RectTransform)go.transform, canvasRect.x, canvasRect.y, canvasRect.width, canvasRect.height);
            Text t = go.GetComponent<Text>(); t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = anchor; t.color = c; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        private GameObject _plusStamina, _plusMaterials;
        public const int LowStaminaAtOrBelow = 30, LowMaterialsBelow = 250;
        private static GameObject RechargePlus(Transform root, string name, Rect rect)
        {
            var holder = new GameObject(name + "_Holder", typeof(RectTransform)); holder.transform.SetParent(root, false); UISharedFoundation.StretchFull((RectTransform)holder.transform);
            Sprite plus = Resources.Load<Sprite>("UI/Chrome3DV1/pieces/Button_Plus");
            if (plus != null) Img(holder.transform, name + "_Icon", plus, rect);
            else { Image dot = Img(holder.transform, name + "_Dot", null, rect); dot.color = new Color(0.2f, 0.5f, 0.8f, 1f); }
            Hit(holder.transform, name, rect, () => EmpireHomeRoutes.Invoke("HudPill_Stamina"));
            holder.SetActive(false);
            return holder;
        }

        private static Button Hit(Transform parent, string name, Rect canvasRect, UnityAction action)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Px((RectTransform)go.transform, canvasRect.x, canvasRect.y, canvasRect.width, canvasRect.height);
            Image im = go.GetComponent<Image>(); im.color = new Color(1f, 1f, 1f, 0.004f); im.raycastTarget = true;
            Button b = go.GetComponent<Button>(); b.targetGraphic = im; b.transition = Selectable.Transition.None; b.onClick.AddListener(() => Debug.Log("[CR-596] chrome tap " + name)); b.onClick.AddListener(action);
            return b;
        }

        public static EmpireHomeChrome Build(Transform canvas, Font body, Font display, EmpireLivingSceneView view)
        {
            var c = new EmpireHomeChrome { _view = view };
            Font f = display != null ? display : body;
            c.Root = new GameObject("HomeChrome", typeof(RectTransform));
            c.Root.transform.SetParent(canvas, false);
            var rr = (RectTransform)c.Root.transform; rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            Color cream = new Color(0.95f, 0.9f, 0.79f);
            Transform root = c.Root.transform;

            // CR-209 (HOME_HUD_MAP): every plate below is a Home3DV1 piece cut from the owner-approved UX107 HUD sheet (GUI-154); text sits in each piece's measured fields.
            const string Fields = "UI/plate_text_fields_home3dv1";
            Color gold = new Color(0.95f, 0.8f, 0.4f);
            Rect At(string piece, string field, Rect on) { PlateField fl = PlateTextField.Load(piece, field, Fields); return PlateTextField.FractionsToRect(fl, on); }
            Text Lab(Transform parent, string name, string piece, string field, Rect on, int size, TextAnchor anchor, Color col, int min = 18)
            {
                Text t = Txt(parent, name, f, size, At(piece, field, on), anchor, col);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = size; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
                return t;
            }

            // CR-361 (Clean v2): no plates. Dark gradient strips (top 90 px, bottom 140 px, 45 percent) behind the HUD text; a round avatar badge; icon + number resources; a left RAIL of round icon buttons;
            // four round bottom-nav buttons with the label under each.
            Font num = HomeArtBoundLayout.ButtonFont() != null ? HomeArtBoundLayout.ButtonFont() : f;
            Image top = Img(root, "GradientTop", GradientSprite(true), new Rect(0f, 0f, 1920f, 90f)); top.preserveAspect = false; top.color = new Color(0f, 0f, 0f, 0.45f);
            Image bot = Img(root, "GradientBottom", GradientSprite(false), new Rect(0f, 940f, 1920f, 140f)); bot.preserveAspect = false; bot.color = new Color(0f, 0f, 0f, 0.45f);

            // top-left: the active avatar's face in a round badge, the level in a small disc on it, the name beside it
            var badge = new Rect(64f, 40f, 96f, 96f);      // CR-640: inside the safe area (64 / 40); the old 32 / 24 put the portrait ring across the margin ([ALIGN] x 20, y 16)
            c._profilePlate = badge;
            // CR-383: the avatar is the round portrait and the name text only: no ring, no backing disc
            c._face = FaceImage(root, badge);
            // CR-371: no level disc on the face (it read as a stray dot); the level is a line under the name
            c._level = Txt(root, "Level", num, 22, new Rect(180f, 84f, 300f, 32f), TextAnchor.MiddleLeft, new Color(0.95f, 0.8f, 0.4f));
            c._name = Txt(root, "Name", num, 24, new Rect(180f, 44f, 380f, 38f), TextAnchor.MiddleLeft, cream);
            c._role = Txt(root, "Role", f, 22, new Rect(0f, 0f, 1f, 1f), TextAnchor.MiddleLeft, cream); c._role.enabled = false;
            Hit(root, "IdentityHit", new Rect(badge.x, badge.y, 560f, badge.height), () => EmpireHomeRoutes.Invoke("IdentityRoot"));

            // top-right: icon + number for Gold, Gems, Stamina, Materials (text shadow, no plate)
            float rx = 960f;
            Text Res(string name, string cur, float x, float w)
            {
                string pillPiece = cur == "Gold" ? "Pill_Resource_Gold" : cur == "Gems" ? "Pill_Resource_Gems" : cur == "Stamina" ? "Pill_Resource_Energy" : "Pill_Resource_Gold";
                Img(root, "Plate_" + name, Piece(pillPiece), new Rect(x - 8f, 40f, w, 60f));      // CR-652: y >= 40 (the safe area top)
                Sprite ci = CurrencyIcons.ForLabel(cur, 48f);
                if (ci != null) Img(root, "Icon_" + name, ci, new Rect(x, 48f, 44f, 44f));
                Text t = Txt(root, "Value_" + name, num, 32, new Rect(x + 52f, 48f, w - 56f, 44f), TextAnchor.MiddleLeft, cream);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 20; t.resizeTextMaxSize = 32; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
                var sh = UISharedFoundation.PlainShadow(t.gameObject); sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(2f, -2f);
                return t;
            }
            const float pw = 195f, pstep = 215f;      // CR-640: four pills of ONE size (195) and one gap (20), from x 960 to 1792, clear of the menu button (x 1812)
            c._gold = Res("HudPill_Gold", "Gold", rx, pw); c._gems = Res("HudPill_Gems", "Gems", rx + pstep, pw);
            c._stamina = Res("HudPill_Stamina", "Stamina", rx + 2f * pstep, pw); c._materials = Res("HudPill_Materials", "Materials", rx + 3f * pstep, pw);
            c._stripA = new Rect(rx, 48f, 44f, 44f);
            c._staminaNext = Txt(root, "StaminaNext", f, 24, new Rect(rx + 2f * pstep + 52f, 94f, 170f, 22f), TextAnchor.MiddleLeft, new Color(0.8f, 0.9f, 1f)); c._staminaNext.resizeTextForBestFit = true; c._staminaNext.resizeTextMinSize = 18; c._staminaNext.resizeTextMaxSize = 20; /* CR-1279: 22 px high at y 94: it ends at y 116, above the UPGRADE plates (they start at y 118) */ c._staminaNext.horizontalOverflow = HorizontalWrapMode.Overflow;      // CR-602 (P602): 24 px, best-fit never below 18 (the "+1 in 07:12" line)
            Hit(root, "HudPill_Gold", new Rect(rx, 28f, pw, 88f), () => EmpireHomeRoutes.Invoke("HudPill_Gold"));
            Hit(root, "HudPill_Gems", new Rect(rx + pstep, 28f, pw, 88f), () => EmpireHomeRoutes.Invoke("HudPill_Gems"));
            Hit(root, "HudPill_Stamina", new Rect(rx + 2f * pstep, 28f, pw, 88f), () => EmpireHomeRoutes.Invoke("HudPill_Stamina"));
            // P2665: a small "+" recharge entry at the corner of the Stamina and Materials pills, shown only while that value is low; it opens Shop > Supplies
            c._plusStamina = RechargePlus(root, "HudPlus_Stamina", new Rect(rx + 2f * pstep + pw - 38f, 84f, 40f, 40f));
            c._plusMaterials = RechargePlus(root, "HudPlus_Materials", new Rect(rx + 3f * pstep + pw - 38f, 84f, 40f, 40f));

#if MOD_DEMO_DATA
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn)      // CR-173: the persistent review-build tag, small, at the top between the badge and the resources
            {
                Text rt = Txt(root, "ReviewBuildTag", f, 22, new Rect(600f, 40f, 300f, 30f), TextAnchor.MiddleCenter, cream);
                rt.text = MyriadOfDragons.Metagame.ReviewBuild.Tag;
            }
#endif

            // the left RAIL: round icon buttons, 88 px, label under, red count badge; only the routes that exist in this build
            Sprite PieceOrNull(string res) => res != null ? EmpireSpriteLoader.Load(res) : null;
            // CR-631: the Home3DV1 round rail icons (256 x 256, drawn 96 x 96 like the bottom nav); the old RevampV2Approved 96 x 96 piece only when the new one is missing
            Sprite RailIcon(string piece, int oldIndex) => PieceOrNull("UI/Home3DV1/pieces/" + piece) ?? PieceOrNull(HomeArtBoundLayout.RailIconResources[oldIndex]);
            // CR-720 (P720): the two control groups read as two groups: the rail (Quests, Events, Shop, Chat, World Map, Guild) and the bottom nav (Story, Cards, Vanguard, Spells) each stand on a soft dark backing; no entry is removed
            Img(root, "RailBacking", null, new Rect(60f, 146f, 160f, MyriadOfDragons.UI.GuidedTutorial.Ftue.InWindow ? 150f : 792f)).color = new Color(0.03f, 0.05f, 0.09f, 0.42f);
            Img(root, "NavBacking", null, new Rect(590f, 856f, 740f, 170f)).color = new Color(0.03f, 0.05f, 0.09f, 0.74f);      // CR-1279: a firmer backing: the STORY / CARDS / VANGUARD / SPELLS labels no longer lie over the buildings
            var rail = new List<(string label, string route, Sprite icon, bool chat, bool counts)>();
            rail.Add(("QUESTS", "HomeRail_Quests", RailIcon("Nav_Round_Quests_256", 0), false, true));      // CR-645 / P461: Quests are always shown; locked (dimmed, padlock, message) until Stage 1-3 is won
            rail.Add(("EVENTS", "HomeEvents", PieceOrNull("UI/Home3DV1/pieces/Nav_Round_Events_256") ?? PieceOrNull("UI/Home3DV1/pieces/Medallion_Star"), false, false));      // CR-635: the Home3DV1 round Events icon; the star medallion only when it is missing
            rail.Add(("SHOP", "HomeRail_Shop", RailIcon("Nav_Round_Shop_256", 3), false, false));
            if (EmpireHomeRoutes.Exists("HomeRail_Chat") || EmpireHomeRoutes.ChatAllowed) { Sprite chatIcon = PieceOrNull("UI/Home3DV1/pieces/Nav_Round_Chat_256"); rail.Add(("CHAT", "HomeRail_Chat", chatIcon, chatIcon == null, false)); }      // CR-635: the Home3DV1 round Chat icon; the code-drawn bubble (disc, tail, three dots) is drawn only when the icon is missing
            if (EmpireHomeRoutes.Exists("HomeRail_Guild")) rail.Add(("GUILD HALL", "HomeRail_Guild", RailIcon("Nav_Round_GuildHall_256", 2), false, false));      // CR-553: Guild Hall had no entry on the master Home; the Home's own route (present only when the Guild module is on)
            if (EmpireHomeRoutes.Exists("HomeRail_WorldMap") || EmpireHomeRoutes.WorldMapAllowed) rail.Add(("WORLD MAP", "HomeRail_WorldMap", RailIcon("Nav_Round_WorldMap_256", 1), false, false));      // WORLDMAP: below Guild Hall
            for (int i = 0; i < rail.Count; i++)
            {
                var it = rail[i]; float cy = 164f + i * 130f; /* CR-1279: 130 px pitch (was 124): the 88 px icon, its 28 px label and an 8 px gap fit */ var cr = new Rect(88f, cy, 88f, 88f);      // CR-640: even 124 px pitch from y 164 (below the commander block); centre x 132 so the widest label (GUILD HALL, about 130 px) starts at x 67, never under 64 from the left edge
                RoundButton(root, "Rail_" + it.label, cr, it.icon, it.chat);
                if (it.route == "HomeRail_Chat")
                {      // P2686: the unread dot on CHAT (a channel has an unseen message), like the retired rail
                    Image chatDot = Img(root, "RailChatDot", ArcaneUiSprites.Disc(), new Rect(cr.xMax - 10f, cr.y + 4f, 26f, 26f)); chatDot.color = new Color(0.92f, 0.16f, 0.14f, 1f);
                    chatDot.gameObject.SetActive(HomePagePresenter.ChatUnreadCount() > 0);
                }
                 Text lb = Txt(root, "Label_" + it.label, num, 18, new Rect(cr.x - 44f, cr.yMax + 4f, cr.width + 88f, 30f), TextAnchor.MiddleCenter, cream);      // R4 audit: a 30 px band right under its icon (it was 250 px tall, middle-anchored: the label sat 130 px below its icon, on top of the next rail entry)
                 lb.resizeTextForBestFit = false; lb.fontSize = 18; lb.horizontalOverflow = HorizontalWrapMode.Overflow; lb.verticalOverflow = VerticalWrapMode.Truncate;
                lb.text = it.label; var lsh = lb.gameObject.AddComponent<Shadow>(); lsh.effectColor = new Color(0f, 0f, 0f, 0.85f); lsh.effectDistance = new Vector2(2f, -2f);
                if (it.counts) { Rect bd = new Rect(cr.xMax - 28f, cr.y - 6f, 34f, 34f); Img(root, "BadgeDisc_" + it.label, ArcaneUiSprites.Disc(), bd).color = new Color(0.86f, 0.14f, 0.14f, 0f); c._questsCount = Txt(root, "Count_" + it.label, num, 26, bd, TextAnchor.MiddleCenter, new Color(1f, 0.32f, 0.3f)); c._questsBadge = root.Find("BadgeDisc_" + it.label).gameObject; }      // CR-383: the count is red text, no disc
                string route = it.route;
                bool railLocked = route == "HomeRail_Quests" && MyriadOfDragons.UI.GuidedTutorial.Ftue.IsLocked(MyriadOfDragons.UI.GuidedTutorial.Ftue.Feature.Quests);
                if (railLocked) { LockLook(root, "Rail_" + it.label + "_Icon", cr, "1-3", true); Hit(root, "RailHit_" + it.label, new Rect(cr.x - 10f, cr.y - 4f, 108f, 118f), () => LockToast(root, "1-3")); }
                else Hit(root, "RailHit_" + it.label, new Rect(cr.x - 10f, cr.y - 4f, 108f, 118f), () => EmpireHomeRoutes.Invoke(route));
            }
            {      // CR-720 (P720): the map's zoom and recentre: three round buttons, 88 px hit areas, on the Home3DV1 Orb_Hud_Blue (existing piece): + zooms in, - zooms out, the star recentres on the castle (the opening view)
                const float zx = 1768f, zy0 = 520f, zs = 88f, zg = 12f;
                string[] zName = { "MapZoomIn", "MapZoomOut", "MapRecentre" }, zGlyph = { "+", "-", null };
                for (int zi = 0; zi < 3; zi++)
                {
                    var zr = new Rect(zx, zy0 + zi * (zs + zg), zs, zs); int dir = zi == 0 ? 1 : -1, which = zi;
                    Img(root, zName[zi] + "_Orb", Piece("Orb_Hud_Blue"), new Rect(zr.x + 6f, zr.y + 6f, zs - 12f, zs - 12f)).preserveAspect = true;
                    if (zGlyph[zi] != null) { Text zt = Txt(root, zName[zi] + "_Glyph", num, 48, zr, TextAnchor.MiddleCenter, cream); zt.text = zGlyph[zi]; }
                    else { Img(root, zName[zi] + "_Star", Piece("Medallion_Star"), new Rect(zr.x + 22f, zr.y + 22f, zs - 44f, zs - 44f)).preserveAspect = true; }
                    Hit(root, zName[zi], zr, () => { var pilot = EmpireWorldPilot.Instance; if (pilot == null) return; if (which == 2) pilot.HomeRecentre(); else pilot.HomeZoomStep(dir); });
                }
            }
            {      // CR-1077 (P1077): the HERO RAIL: up to THREE small round portraits of the active deck down the right edge (CR-1089: hit areas y 184-454, clear of the UPGRADE plates above (y 118-168, so 16 px gap) and of the map zoom buttons below (they start at y 520, so 66 px gap); the MENU button ends at y 116), a tap opens the Formation screen. Existing card art only.
                var prof = MyriadOfDragons.Data.SaveManager.SaveData; var deckIds = prof != null ? prof.activeDeckCardIds : null;
                bool railOk = deckIds != null && deckIds.Count > 0 && !MyriadOfDragons.UI.GuidedTutorial.Ftue.InWindow && !MyriadOfDragons.UI.GuidedTutorial.Ftue.IsLocked(MyriadOfDragons.UI.GuidedTutorial.Ftue.Feature.Cards);
                var shownIds = new List<string>();
                for (int hi = 0; railOk && hi < deckIds.Count && shownIds.Count < 3; hi++)
                {
                    Sprite hpic = UnitHpBar.TagPortrait(deckIds[hi]); if (hpic == null) continue;
                    int slot = shownIds.Count; shownIds.Add(deckIds[hi]);
                    var pr = new Rect(1780f, 184f + slot * 90f + 8f, 72f, 72f);      // CR-1089: from y 184, below the two UPGRADE plates (about x 1430-1890, y 118-168)
                    Image hring = Img(root, "HeroRail_" + slot + "_Ring", ArcaneUiSprites.Disc(), pr); hring.color = new Color(0.95f, 0.78f, 0.34f, 1f);
                    var hm = new GameObject("Mask", typeof(RectTransform), typeof(Image), typeof(Mask)); hm.transform.SetParent(hring.transform, false);
                    var hmr = (RectTransform)hm.transform; hmr.anchorMin = Vector2.zero; hmr.anchorMax = Vector2.one; hmr.offsetMin = new Vector2(3f, 3f); hmr.offsetMax = new Vector2(-3f, -3f);
                    Image hmi = hm.GetComponent<Image>(); hmi.sprite = ArcaneUiSprites.Disc(); hmi.raycastTarget = false; hm.GetComponent<Mask>().showMaskGraphic = false;
                    var hp = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)); hp.transform.SetParent(hm.transform, false);
                    var hpr = (RectTransform)hp.transform; hpr.anchorMin = Vector2.zero; hpr.anchorMax = Vector2.one; hpr.offsetMin = hpr.offsetMax = Vector2.zero;
                    RawImage hpi = hp.GetComponent<RawImage>(); hpi.texture = hpic.texture; hpi.uvRect = CoverCrop.Uv(hpic, 1f); hpi.raycastTarget = false;      // CR-1171: cropped from the centre of the picture, never stretched
                    string cardId = deckIds[hi];
                    Hit(root, "HeroRailHit_" + slot, new Rect(1768f, 184f + slot * 90f, 88f, 88f), () => { Debug.Log("[HERORAIL] tap=formation card=" + cardId); var home = HomePagePresenter.Primary; if (home != null) home.OpenLineup(); });
                }
                if (shownIds.Count > 0)
                {   // CR-1144: a first-time player does not know what the round portraits are: a small caption under the last one
                    Text tl = Txt(root, "HeroRailLabel", num, 18, new Rect(1768f, 184f + shownIds.Count * 90f - 4f, 88f, 24f), TextAnchor.MiddleCenter, cream);
                    tl.text = MyriadOfDragons.UI.StringTable.T("home.hero_rail", "TEAM"); var tsh = tl.gameObject.AddComponent<Shadow>(); tsh.effectColor = new Color(0f, 0f, 0f, 0.85f); tsh.effectDistance = new Vector2(2f, -2f);
                }
                Debug.Log("[HERORAIL] shown=" + shownIds.Count + " ids=" + string.Join(",", shownIds) + (railOk ? string.Empty : " hidden=first-session-or-no-deck"));
            }
            {      // MENU: a small round button at the top right corner (Settings)
                var mr = new Rect(1812f, 40f, 64f, 64f);      // CR-652: y >= 40
                RoundButton(root, "Menu", mr, null, false);
                Text mt = Txt(root, "MenuGlyph", num, 32, mr, TextAnchor.MiddleCenter, cream); mt.text = "≡";
                Hit(root, "MenuHit", new Rect(mr.x - 12f, mr.y - 12f, 88f, 88f), () => EmpireHomeRoutes.Invoke("HomeRail_Menu"));
            }

            // the bottom nav: four round icon buttons (110 px) with the label UNDER each, centred at the bottom; STORY, CARDS, VANGUARD, SPELLS
            string[] navName = { "Nav_Story", "Nav_Cards", "Nav_Vanguard", "Nav_Spells" };
            string[] navLabel = { "STORY", "CARDS", "VANGUARD", "SPELLS" };
            string[] navRoute = { "Pillar_0_STORY", "Pillar_1_CARDS", "Pillar_3_ACTIVITIES", "HomeRail_Spells" };
            Sprite[] navIcon = { Piece("Nav_Round_Story_256") ?? Load("UI/HomeV3/home_icon_story_v3"), Piece("Nav_Round_Cards_256") ?? Load("UI/HomeV3/home_icon_cards_v3"), Piece("Nav_Round_Battle_256") ?? Load("UI/HomeV3/home_icon_battle_v3"), EmpireSpriteLoader.Load("UI/AvatarSpells3DV1/pieces/Spell_Orb_Fire") };
            const float nb = 110f, pitch = 190f;
            float nx0 = (1920f - (3f * pitch + nb)) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float x = nx0 + i * pitch; var nr = new Rect(x, 868f, nb, nb);
                RoundButton(root, navName[i] + "_Round", nr, navIcon[i], false);
                Text nl = Txt(root, navName[i] + "_Label", num, 24, new Rect(x - 46f, nr.yMax + 4f, nb + 92f, 36f), TextAnchor.MiddleCenter, cream);
                nl.resizeTextForBestFit = true; nl.resizeTextMinSize = 18; nl.resizeTextMaxSize = 24; nl.horizontalOverflow = HorizontalWrapMode.Wrap; nl.verticalOverflow = VerticalWrapMode.Truncate;
                nl.text = navLabel[i]; var nsh = nl.gameObject.AddComponent<Shadow>(); nsh.effectColor = new Color(0f, 0f, 0f, 0.85f); nsh.effectDistance = new Vector2(2f, -2f);
                string route = navRoute[i];
                string lockStage = i == 1 && MyriadOfDragons.UI.GuidedTutorial.Ftue.IsLocked(MyriadOfDragons.UI.GuidedTutorial.Ftue.Feature.Cards) ? "1-1" : i == 3 && MyriadOfDragons.UI.GuidedTutorial.Ftue.IsLocked(MyriadOfDragons.UI.GuidedTutorial.Ftue.Feature.Spells) ? "1-2" : null;      // CR-645 / P461: Cards after 1-1, Spells after 1-2: shown, locked, never opened
                if (lockStage == null && i == 3 && !MyriadOfDragons.UI.GuidedTutorial.Ftue.BypassGates && Application.isPlaying && PlayerPrefs.GetInt("mod.ftue.spells_seen", 0) == 0 && MyriadOfDragons.UI.GuidedTutorial.Ftue.Won(MyriadOfDragons.Data.SaveManager.SaveData, "1-2"))
                { PlayerPrefs.SetInt("mod.ftue.spells_seen", 1); PlayerPrefs.Save(); MyriadOfDragons.UI.GuidedTutorial.Ftue.Funnel("spells_unlocked"); RevealToast(root, MyriadOfDragons.UI.GuidedTutorial.Ftue.SpellsUnlocked); }
                if (i == 2 && !MyriadOfDragons.UI.GuidedTutorial.Ftue.BypassGates && Application.isPlaying && PlayerPrefs.GetInt("mod.ftue.tavern_seen", 0) == 0 && MyriadOfDragons.UI.GuidedTutorial.Ftue.Won(MyriadOfDragons.Data.SaveManager.SaveData, "1-3"))
                { PlayerPrefs.SetInt("mod.ftue.tavern_seen", 1); PlayerPrefs.Save(); MyriadOfDragons.UI.GuidedTutorial.Ftue.Funnel("tavern_unlocked"); RevealToast(root, MyriadOfDragons.UI.GuidedTutorial.Ftue.TavernUnlocked); }      // CR-1567 (P1567 item 2): the Tavern reveal, once, the first time Home is shown after Stage 1-3 is won      // P461: the 'Spells unlocked' reveal, once, the first time Home is shown after Stage 1-2 is won
                if (lockStage == null && i == 3 && MyriadOfDragons.UI.GuidedTutorial.Ftue.ShouldPulseSpells) { Transform spIcon = root.Find(navName[i] + "_Icon"); if (spIcon != null && spIcon.GetComponent<MyriadOfDragons.UI.GuidedTutorial.FtuePulse>() == null) spIcon.gameObject.AddComponent<MyriadOfDragons.UI.GuidedTutorial.FtuePulse>(); }      // P536: the Spells entry pulses until it is opened once
                if (MyriadOfDragons.UI.GuidedTutorial.Ftue.InWindow)      // CR-580 (P580): Story is the one dominant entry; the other nav icons recede to 80 percent
                {
                    Transform ftueNavIcon = root.Find(navName[i] + "_Icon");
                    if (ftueNavIcon != null)
                    {
                        if (i == 0) { if (ftueNavIcon.GetComponent<MyriadOfDragons.UI.GuidedTutorial.FtueStoryFocus>() == null) ftueNavIcon.gameObject.AddComponent<MyriadOfDragons.UI.GuidedTutorial.FtueStoryFocus>(); }
                        else if (lockStage == null) { Image navImg = ftueNavIcon.GetComponent<Image>(); if (navImg != null) { Color nc = navImg.color; nc.a *= 0.8f; navImg.color = nc; } }
                    }
                }
                if (lockStage != null) { LockLook(root, navName[i] + "_Icon", nr, lockStage, false); Hit(root, navName[i], new Rect(x - 20f, nr.y - 6f, nb + 40f, nb + 46f), () => LockToast(root, lockStage)); }
                else Hit(root, navName[i], new Rect(x - 20f, nr.y - 6f, nb + 40f, nb + 46f), () => EmpireHomeRoutes.Invoke(route));
            }

            // CR-377: the chat ticker: the last 3 guild / world lines, plain shadowed text, no box, bottom left above the quest bar; a tap opens Chat. Read from the client's own cache (no call here).
            if (MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Chat) && MyriadOfDragons.UI.AgeGate.SocialAllowed && !MyriadOfDragons.UI.GuidedTutorial.Ftue.InWindow)      // CR-574: no chat / guild ticker inside the first-session window
            {
                // QA 2026-11-08 (owner screenshot 70): the ticker was unreadable over the scene. It now stands on ONE solid dark pill, in Cinzel at a fixed 22 px (the old Home's own chat preview is retired, so this is the only one).
                // P596-3: keep the preview above the lower building band and make
                // its one-line footprint short enough not to cover Guild Hall.
                const float tickerX = 214f, tickerY = 742f, tickerWidth = 300f, tickerHeight = 38f;
                Image tickerPill = Img(root, "ChatTickerPill", null, new Rect(tickerX, tickerY, tickerWidth, tickerHeight)); c._tickerPillImg = tickerPill; tickerPill.preserveAspect = false; tickerPill.sprite = TickerPillSprite(); tickerPill.enabled = tickerPill.sprite != null; tickerPill.color = Color.white;
                Font cinzel = HomeArtBoundLayout.CinzelBold() != null ? HomeArtBoundLayout.CinzelBold() : f;
                for (int i = 0; i < 1; i++)
                {
                    Text tl = Txt(root, "ChatTicker_" + i, cinzel, 18, new Rect(tickerX + 18f, tickerY + 4f, tickerWidth - 36f, 34f), TextAnchor.MiddleLeft, cream);      // CR-1279: 18 px of padding each side inside its pill
                    tl.horizontalOverflow = HorizontalWrapMode.Overflow; tl.verticalOverflow = VerticalWrapMode.Overflow; tl.resizeTextForBestFit = true; tl.resizeTextMinSize = 14; tl.resizeTextMaxSize = 18; tl.fontSize = 18;
                    var tsh = tl.gameObject.AddComponent<Shadow>(); tsh.effectColor = new Color(0f, 0f, 0f, 0.9f); tsh.effectDistance = new Vector2(2f, -2f);
                    c._chatTicker[i] = tl;
                }
                Hit(root, "ChatTickerHit", new Rect(tickerX, tickerY + tickerHeight - 88f, tickerWidth - 16f, 88f), () => EmpireHomeRoutes.Invoke(HomeArtBoundLayout.Chat.Name));
                c.RefreshChatTicker();
            }

            // the big BUILD / DONE orb (bottom right, inside the safe area): the build mode of the scene
            c.BuildOrb(root, new Rect(1640f, 818f, 232f, 230f), f);
            if (!BuildOrbVisible) { Transform orb = root.Find("Nav_Build"); if (orb != null) orb.gameObject.SetActive(false); }
            {      // P2686: the one-time first-visit hint (STORY, then BUILD) in the first-battle Arcane guide style; passive, two small buttons, shown once
                var keepClear = new List<Rect> { new Rect(60f, 146f, 160f, 792f), new Rect(560f, 20f, 1330f, 100f), new Rect(1740f, 180f, 130f, 300f) };
                EmpireHomeHint.Attach(root, f, new Rect(600f, 862f, 150f, 156f), BuildOrbVisible ? new Rect(1640f, 818f, 232f, 230f) : (Rect?)null, keepClear);
            }      // CR-555: beta decision: no 3D build mode, so no BUILD orb on the Home HUD (a no-op button is worse than none); the code path stays
            return c;
        }

        private static Sprite _gradTop, _gradBottom;
        /// <summary>CR-361: a vertical black-to-clear gradient (top strip: dark at the top edge; bottom strip: dark at the bottom edge), tinted by the Image colour.</summary>
        private static Sprite GradientSprite(bool darkAtTop)
        {
            if (darkAtTop ? _gradTop != null : _gradBottom != null) return darkAtTop ? _gradTop : _gradBottom;
            var tex = new Texture2D(2, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 64; y++) { float t = y / 63f; float a = darkAtTop ? t : 1f - t; for (int x = 0; x < 2; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a))); }
            tex.Apply(); Sprite sp = Sprite.Create(tex, new Rect(0, 0, 2, 64), new Vector2(0.5f, 0.5f), 100f);
            if (darkAtTop) _gradTop = sp; else _gradBottom = sp; return sp;
        }

        /// <summary>CR-361: a round, plate-less button: a dark translucent disc with a thin gold ring, the icon inside (or a drawn speech bubble for Chat).</summary>
        /// <summary>P461: a locked entry keeps its place: the icon dimmed, a small padlock on its corner and "Unlocks after Stage x-y" under the label (18 px, the floor).</summary>
        private static void LockLook(Transform root, string iconName, Rect cell, string stage, bool rail)
        {
            Transform ic = root.Find(iconName);
            if (ic != null) { Image im = ic.GetComponent<Image>(); if (im != null) im.color = new Color(0.45f, 0.45f, 0.5f, 0.8f); }
            Sprite lockSp = Resources.Load<Sprite>("UI/Empire/States/Icon_Locked_Cutout") ?? Resources.Load<Sprite>("UI/Icons3D/Icon_Locked");
            Image pad = Img(root, iconName + "_Padlock", lockSp, new Rect(cell.center.x + 10f, cell.center.y + 8f, 40f, 40f)); pad.preserveAspect = true;
            Text msg = Txt(root, iconName + "_LockedText", (Font)null, 18, new Rect(cell.center.x - 90f, cell.yMax + (rail ? 30f : 38f), 180f, 24f), TextAnchor.MiddleCenter, new Color(0.9f, 0.82f, 0.6f));
            msg.font = root.GetComponentInChildren<Text>() != null ? root.GetComponentInChildren<Text>().font : msg.font;
            msg.text = LockedMessage(stage); msg.resizeTextForBestFit = true; msg.resizeTextMinSize = 18; msg.resizeTextMaxSize = 18; msg.horizontalOverflow = HorizontalWrapMode.Wrap; msg.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static string LockedMessage(string stage) => StringTable.F("ftue.locked", "Unlocks after Stage {0}", stage);

        /// <summary>P461: the tap on a locked entry shows its message for 2.5 s and opens nothing.</summary>
        private static void LockToast(Transform root, string stage)
        {
            Transform t = root.Find("LockToast"); Text tx;
            if (t == null)
            {
                tx = Txt(root, "LockToast", root.GetComponentInChildren<Text>() != null ? root.GetComponentInChildren<Text>().font : null, 30, new Rect(560f, 770f, 800f, 48f), TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.6f));
                var sh = tx.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f);
            }
            else tx = t.GetComponent<Text>();
            tx.text = LockedMessage(stage); tx.gameObject.SetActive(true); tx.transform.SetAsLastSibling();
            HomePagePresenter home = HomePagePresenter.Primary; if (home != null) { home.StartCoroutine(HideLockToast(tx.gameObject)); }
            Debug.Log("[FTUE] locked entry tapped: " + LockedMessage(stage));
        }

        /// <summary>P461: a one-time line ("Spells unlocked") over the bottom nav for 3 s.</summary>
        private static void RevealToast(Transform root, string text)
        {
            Text tx = Txt(root, "RevealToast", root.GetComponentInChildren<Text>() != null ? root.GetComponentInChildren<Text>().font : null, 34, new Rect(560f, 770f, 800f, 52f), TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.5f));
            tx.text = text; var sh = tx.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(2f, -2f); tx.transform.SetAsLastSibling();
            HomePagePresenter home = HomePagePresenter.Primary; if (home != null) home.StartCoroutine(HideLockToast(tx.gameObject));
        }

        private static System.Collections.IEnumerator HideLockToast(GameObject go) { yield return new WaitForSecondsRealtime(2.5f); if (go != null) go.SetActive(false); }

        private static void RoundButton(Transform root, string name, Rect r, Sprite icon, bool bubble)
        {
            if (icon != null && icon.name.Contains("Nav_Round_") && name.StartsWith("Rail_", System.StringComparison.Ordinal))
            {
                Image rr = Img(root, name + "_Icon", icon, new Rect(r.center.x - 48f, r.center.y - 48f, 96f, 96f)); rr.preserveAspect = true; return;      // CR-631: a rail round icon is a whole button: 96 x 96, 1:1, centred on its 88 px cell (hit area 108 x 118 stays)
            }
            if (name.StartsWith("Nav_", System.StringComparison.Ordinal))
            {
                bool round = icon != null && (icon.name.Contains("Nav_Round_"));      // CR-623: the Home3DV1 round icons are whole buttons (256 x 256): no plate behind, drawn 96 x 96 centred in the 110 cell, 1:1
                if (round) { Image ri = Img(root, name + "_Icon", icon, new Rect(r.center.x - 48f, r.center.y - 48f, 96f, 96f)); ri.preserveAspect = true; return; }
                string piece = name.Contains("Story") ? "Nav_Plate_Story" : name.Contains("Cards") ? "Nav_Plate_Cards_V3" : name.Contains("Vanguard") ? "Nav_Plate_Battle_V3" : "Nav_Plate_Book";
                Img(root, name + "_Plate", Piece(piece), r);
            }
            // CR-383: icon only: no ring, no disc, no frame behind it
            if (icon != null) Img(root, name + "_Icon", icon, new Rect(r.x + r.width * 0.06f, r.y + r.height * 0.06f, r.width * 0.88f, r.height * 0.88f));
            if (bubble)
            {
                Image bb = Img(root, name + "_Bubble", ArcaneUiSprites.Disc(), new Rect(r.x + r.width * 0.2f, r.y + r.height * 0.24f, r.width * 0.6f, r.height * 0.4f)); bb.color = Color.white; bb.preserveAspect = false;
                Image tail = Img(root, name + "_Tail", ArcaneUiSprites.Disc(), new Rect(r.x + r.width * 0.3f, r.y + r.height * 0.55f, r.width * 0.16f, r.height * 0.18f)); tail.color = Color.white; tail.preserveAspect = false;
                for (int d = 0; d < 3; d++) { Image dot = Img(root, name + "_Dot" + d, ArcaneUiSprites.Disc(), new Rect(r.x + r.width * (0.33f + d * 0.14f), r.y + r.height * 0.4f, r.width * 0.08f, r.width * 0.08f)); dot.color = new Color(0.2f, 0.3f, 0.6f, 1f); }
            }
        }

        /// <summary>CR-361: the active avatar's face inside the round badge: the figure (or the Sovereign bust) top-aligned so the head fills the circle, cut by a circular mask.</summary>
        private static Image FaceImage(Transform root, Rect badge)
        {
            var go = new GameObject("AvatarFace", typeof(RectTransform), typeof(Image), typeof(Mask)); go.transform.SetParent(root, false);
            Px((RectTransform)go.transform, badge.x, badge.y, badge.width, badge.height);
            Image m = go.GetComponent<Image>(); m.sprite = ArcaneUiSprites.Disc(); m.raycastTarget = false; go.GetComponent<Mask>().showMaskGraphic = false;
            var pic = new GameObject("Picture", typeof(RectTransform), typeof(Image)); pic.transform.SetParent(go.transform, false);
            Image pi = pic.GetComponent<Image>(); pi.raycastTarget = false; pi.preserveAspect = false; pi.enabled = false;
            return pi;
        }

        private void BindFace(PlayerProfile profile)
        {
            if (_face == null) return;
            var look = AvatarAppearance.Resolve(AvatarAppearanceStore.Get(profile), null, AvatarAppearance.OwnedCardIds(profile), id => Resources.Load<Sprite>(id) != null || EmpireSpriteLoader.Load(id) != null);
            string key = look != null ? look.Resource : "UI/Portraits/Sovereign";
            if (key == _faceKey && _face.sprite != null) return;
            Sprite sp = (look != null ? EmpireSpriteLoader.Load(look.Resource) : null) ?? Resources.Load<Sprite>("UI/Portraits/Sovereign");
            _faceKey = key; if (sp == null) return;
            _face.sprite = sp; _face.enabled = true;
            float aspect = sp.rect.height / Mathf.Max(1f, sp.rect.width), w = 1.25f;      // a little wider than the circle, top-aligned: the head fills it
            var rt = _face.rectTransform; rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            float d = ((RectTransform)_face.transform.parent).rect.width > 1f ? ((RectTransform)_face.transform.parent).rect.width : 104f;
            rt.sizeDelta = new Vector2(d * w, d * w * aspect); rt.anchoredPosition = new Vector2(0f, d * 0.08f);
        }

        private Text Pill(Transform root, Font f, HomeArtBoundLayout.Control control, string spritePath, string hitName, bool route)
        {
            Rect r = HomeArtBoundLayout.ToCanvas(control.Src);
            var pill = new Rect(r.x - 6f, r.y - 4f, r.width + 12f, r.height + 8f);
            Img(root, "Pill_" + hitName, Load(spritePath), pill);
            // CR-167: the icon well is filled with the currency's own icon (CurrencyIcons CI_*), and the value is right-aligned and best-fit inside the rest of the pill
            string cur = hitName.Replace("HudPill_", string.Empty);
            Sprite ci = CurrencyIcons.ForLabel(cur, 32f);
            if (ci != null) Img(root, "Icon_" + hitName, ci, new Rect(pill.x + 12f, pill.y + (pill.height - 34f) * 0.5f, 34f, 34f));
            Text t = Txt(root, "Value_" + hitName, f, 28, new Rect(pill.x + pill.width * 0.30f, Mathf.Max(pill.y, 32f), pill.width * 0.62f, pill.yMax - Mathf.Max(pill.y, 32f)), TextAnchor.MiddleRight, new Color(0.95f, 0.9f, 0.79f));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 28; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            if (route) Hit(root, hitName, pill, () => EmpireHomeRoutes.Invoke(hitName));
            return t;
        }

        /// <summary>CR-209: the large round BUILD / DONE button (Orb_Hud_Blue): a hammer in the ring and the label under it; the same toggle the old BUILD nav button had.</summary>
        private void BuildOrb(Transform root, Rect rect, Font f)
        {
            const string Fields = "UI/plate_text_fields_home3dv1";
            var go = new GameObject("Nav_Build", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            Px((RectTransform)go.transform, rect.x, rect.y, rect.width, rect.height);
            Image bg = go.GetComponent<Image>(); bg.sprite = null; bg.color = new Color(1f, 1f, 1f, 0.004f); bg.raycastTarget = true;      // CR-383: the BUILD icon and its label only: no painted orb behind them
            Button b = go.GetComponent<Button>(); b.targetGraphic = bg; b.transition = Selectable.Transition.None; b.onClick.AddListener(() => ToggleBuild());
            var io = new GameObject("Icon", typeof(RectTransform), typeof(Image)); io.transform.SetParent(go.transform, false);
            PlateField cw = PlateTextField.Load("Orb_Build_Big", "centre_window", Fields);
            var ir = (RectTransform)io.transform; ir.anchorMin = new Vector2(cw.x0, 1f - cw.y0 - (cw.y1 - cw.y0) * 0.62f); ir.anchorMax = new Vector2(cw.x1, 1f - cw.y0); ir.offsetMin = ir.offsetMax = Vector2.zero;
            Image ii = io.GetComponent<Image>(); ii.sprite = Load("UI/EmpireStatesKit/ES_MedallionIcon_Hammers"); ii.preserveAspect = true; ii.raycastTarget = false;
            var lo = new GameObject("Label", typeof(RectTransform), typeof(Text)); lo.transform.SetParent(go.transform, false);
            var lr = (RectTransform)lo.transform; lr.anchorMin = new Vector2(cw.x0, 1f - cw.y1); lr.anchorMax = new Vector2(cw.x1, 1f - cw.y0 - (cw.y1 - cw.y0) * 0.62f); lr.offsetMin = lr.offsetMax = Vector2.zero;
            Text t = lo.GetComponent<Text>(); t.font = f; t.fontSize = 26; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.text = "BUILD"; t.raycastTarget = false; t.color = new Color(0.95f, 0.9f, 0.79f);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = 26; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var ol = lo.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(1.5f, -1.5f);
            _buildLabel = t;
        }

        private void NavButton(Transform root, string name, Rect rect, Sprite icon, string label, Font f, int size, UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            Px((RectTransform)go.transform, rect.x, rect.y, rect.width, rect.height);
            Image bg = go.GetComponent<Image>(); HomeArtBoundLayout.ApplyBronzeFrame(bg); bg.raycastTarget = true;
            Button b = go.GetComponent<Button>(); b.targetGraphic = bg; b.transition = Selectable.Transition.None; b.onClick.AddListener(onClick);
            if (icon != null)
            {
                var io = new GameObject("Icon", typeof(RectTransform), typeof(Image)); io.transform.SetParent(go.transform, false);
                var ir = (RectTransform)io.transform; ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f); ir.pivot = new Vector2(0f, 0.5f); ir.sizeDelta = new Vector2(64f, 64f); ir.anchoredPosition = new Vector2(14f, 0f);
                Image ii = io.GetComponent<Image>(); ii.sprite = icon; ii.preserveAspect = true; ii.raycastTarget = false;
            }
            var lo = new GameObject("Label", typeof(RectTransform), typeof(Text)); lo.transform.SetParent(go.transform, false);
            var lr = (RectTransform)lo.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = new Vector2(icon != null ? 84f : 6f, 0f); lr.offsetMax = new Vector2(-8f, 0f);
            Text t = lo.GetComponent<Text>(); t.font = f; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = icon != null ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter; t.text = label; t.raycastTarget = false;
            t.color = new Color(0.95f, 0.9f, 0.79f);
            // CR-167: the label fits its plate (VANGUARD overflowed at 26 px): best-fit 18..size inside the label rect, one line
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            var ol = lo.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(1.5f, -1.5f);
        }

        /// <summary>CR-555: false for the beta. Set true when a build mode exists on the 3D Home (the orb, its toggle and the 2D living scene build mode stay in the code).</summary>
        public static bool BuildOrbVisible = true;

        /// <summary>CR-113: the chapter panel's GO for the build rows: enters the build mode (no-op when it is already on).</summary>
        public void EnterBuild() { if (_view != null && !_view.BuildMode.Enabled) ToggleBuild(); }

        private void ToggleBuild()
        {
            if (_view == null || !_view.gameObject.activeInHierarchy) return;      // CR-554: BUILD mode (grid, ghost, move) lives on the 2D living scene only; with the 3D world as the Home that scene is hidden, and toggling it flipped the label to DONE with nothing happening
            _view.SetBuildMode(!_view.BuildMode.Enabled);
            if (_buildLabel != null) _buildLabel.text = _view.BuildMode.Enabled ? "DONE" : "BUILD";
        }

        /// <summary>The ticker shows the newest cached lines at the bottom; an empty cache shows nothing (never an invented line).</summary>
        public void RefreshChatTicker()
        {
            if (_chatTicker[0] == null) return;
            string[] lines = MyriadOfDragons.UI.ChatLineCache.Latest(3);
            for (int i = 0; i < _chatTicker.Length; i++) if (_chatTicker[i] != null) { int li = i - (_chatTicker.Length - lines.Length); _chatTicker[i].text = li >= 0 ? OneLine(lines[li]) : string.Empty; }
            if (_tickerPillImg != null) _tickerPillImg.gameObject.SetActive(lines.Length > 0);      // no empty dark box when there is nothing to show
        }

        /// <summary>One ticker line: cut to fit a single 22 px Cinzel line on the pill (an ellipsis marks the cut), so a long message never wraps into the next line.</summary>
        private static string OneLine(string s)
        {
            const int Max = 26;      // CR-1279: shorter, so the ellipsis stands well inside the pill
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Replace('\n', ' ').Trim();
            return s.Length <= Max ? s : s.Substring(0, Max - 3).TrimEnd() + "...";
        }

        private static Sprite _tickerPill;
        /// <summary>The solid dark rounded plate behind the bottom-left text (the chat ticker; the chapter objective uses the same look).</summary>
        public static Sprite TickerPillSprite()
        {
            if (_tickerPill != null) return _tickerPill;
            Color fill = new Color(0.03f, 0.035f, 0.05f, 0.88f);
            return _tickerPill = UISharedFoundation.CreateRoundedPanelSprite(fill, fill, 10);
        }
        public string ChatTickerLineForTests(int i) => _chatTicker[i] != null ? _chatTicker[i].text : null;

        public void Refresh(PlayerProfile profile)
        {
            if (profile == null) return;
            RefreshChatTicker();
            BindFace(profile);
            _name.text = MetagameShellProfileBinding.DisplayNameFor(profile.playerName);
            int lvl = Mathf.Max(1, profile.avatarLevel);
            if (RewardFxPlan.IsLevelUp(_lastSeenLevel, lvl) && Root != null)       // CR-147: the level went up since this screen last saw it (e.g. after a win)
            {
                Rect ringRect = _profilePlate;
                Vector2 rc = ringRect.center;
                RewardFxPlayer.Play(Root.transform, rc, RewardFxPlan.For(RewardFxMoment.LevelUp));
                RewardFxPlayer.Play(Root.transform, rc, new[] { new RewardFxLayer(RewardFxPlan.BurstCoin, new Vector2(220f, 220f), Vector2.zero, 0.15f) });      // CR-230 (7): the coin burst with the level-up pillar
                An7bPlayer.PlayOnce(Root.transform, new Vector2(rc.x - 960f, 540f - rc.y + 110f), new Vector2(560f, 315f), An7bEffects.LevelUpPillar, 0.9f);      // CR-152: the AN-7B pillar of light (added: it reads clearly better than the placeholder shaft alone, which stays beneath it)
            }
            _lastSeenLevel = lvl;
            _level.text = StringTable.F("empirehomechrome.lv", "Lv {0}", lvl); _role.text = StringTable.F("empirehomechrome.avatar_l", "Avatar L{0}", lvl);
            _name.text = MetagameShellProfileBinding.DisplayNameFor(profile.playerName);
            if (_questsCount != null) { int q = MyriadOfDragons.UI.GuidedTutorial.Ftue.InWindow ? 0 : HomePagePresenter.QuestsBadgeCount(profile); _questsCount.text = q > 0 ? q.ToString() : string.Empty; if (_questsBadge != null) _questsBadge.SetActive(q > 0); }
            int goldNow = GoldOverride ?? profile.gold;
            EmpireCountTween.Set(_gold, goldNow >= 0 ? goldNow : 0, GoldOverride.HasValue);      // CR-532: a changed wallet number counts to its new value (the claim moment's own count-up stays exact)
            EmpireCountTween.Set(_gems, MyriadOfDragons.Purchasing.WalletServices.DisplayedWith(profile.gems));
            MyriadOfDragons.Economy.StaminaRegen.Apply(profile, System.DateTime.UtcNow);      // CR-218: bank the regeneration before it is shown
            string regen = MyriadOfDragons.Economy.StaminaRegen.NextLabel(profile, System.DateTime.UtcNow);
            _stamina.text = profile.stamina + "/" + profile.maxStamina;
            if (_staminaNext != null) _staminaNext.text = regen.Length > 0 ? "+1 in " + regen : string.Empty;
            EmpireCountTween.Set(_materials, profile.constructionMaterials);
            if (_plusStamina != null) _plusStamina.SetActive(profile.stamina <= LowStaminaAtOrBelow);
            if (_plusMaterials != null) _plusMaterials.SetActive(profile.constructionMaterials < LowMaterialsBelow);
        }

        /// <summary>The gold pill's centre in canvas px, where the claim moment flies its coins.</summary>
        public Vector2 GoldPillCentre()
        {
            return new Vector2(_stripA.center.x, _stripA.center.y);
        }
    }
}
