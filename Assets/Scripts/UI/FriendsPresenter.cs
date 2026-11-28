using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>FRIENDS screen built to the approved roster mockup (friends_roster_aligned_to_chat_v1): a left menu (Friends / Find Player / Requests),
    /// a wide scrolling roster in the middle with its search bar, the selected friend's profile panel on the right, the bottom bar with the status line
    /// and CLOSE. The CHAT / MAIL / FRIENDS tab header belongs to the Social drawer that hosts this canvas. Everything is wired to
    /// <see cref="IFriendsGateway"/>: list, search, visit, one GIFT control (the profile panel), remove, report / block, requests accept / decline,
    /// find player (add by name or id) and the friend count with its cap.</summary>
    public class FriendsPresenter : MonoBehaviour
    {
        public const string CanvasName = "FriendsCanvas";
        public const int VisibleRowCount = 9;
        public const int FriendCap = 50;

        private enum Page { Friends = 0, Find = 1, Requests = 2 }

        private GameObject _canvasObj;
        private Action _onBack;
        private Text _statusText;
        private Text _friendsCountText;
        private IFriendsGateway _gateway;
        private CancellationTokenSource _cts;
        private List<FriendSummaryDto> _friends = new();
        private string _selectedCounterpartId = string.Empty;
        private string _pendingAddFriendTarget = string.Empty;
        private Page _page = Page.Friends;
        private string _filter = string.Empty;

        // the persistent pieces of the screen; the roster rows and the profile body are rebuilt from the data
        private RectTransform _rosterViewport, _rosterContent, _profileRoot, _profileBody;
        private GameObject _composer, _findRoot;
        private InputField _searchInput, _addInput;
        private readonly Image[] _navBg = new Image[3];
        private readonly Text[] _navLabel = new Text[3];
        private GameObject _navBadge;
        private Text _navBadgeText;
        private readonly List<RowRef> _rowRefs = new List<RowRef>();

        private sealed class RowRef { public string Id; public Image Bg; public Image[] Frame; }

        public GameObject CanvasObjectForTests => _canvasObj;
        public string StatusTextForTests => _statusText != null ? _statusText.text : null;
        public int FriendCountForTests => _friends.Count;
        public string SelectedCounterpartIdForTests => _selectedCounterpartId ?? string.Empty;
        public string PageForTests => _page.ToString();
        public int RosterRowCountForTests => _rowRefs.Count;

        public void Initialize(Action onBack, IFriendsGateway gateway = null)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.BetaUnlockAllEnabled) { onBack?.Invoke(); return; }
            _onBack = onBack;
            if (MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled)
                _gateway = gateway ?? new MyriadOfDragons.Metagame.DemoData.DemoFriendsGateway();
#if MOD_DEMO_DATA
            else
            _gateway = gateway ?? new MyriadOfDragons.Metagame.DemoData.DemoFriendsGateway();
#else
            else _gateway = gateway ?? new UnityCloudCodeFriendsGateway();
#endif
            BuildUI();
        }

        public FriendsActionResult MessageForTests()
        {
            var r = FriendsOpenValues.TryMessage();
            SetStatus(r.Message);
            return r;
        }

        public Task<ListFriendsGatewayResult> RefreshFriendsForTests() => RefreshFriendsAsync();

        public Task<GiftGatewayResult> GiftSelectedForTests() => SendGiftAsync();

        public Task<FriendGatewayResult> AddFriendForTests(string targetAccountId)
        {
            _pendingAddFriendTarget = targetAccountId ?? string.Empty;
            return SendAddFriendAsync();
        }

        // ---------------------------------------------------------------- palette (the mockup: dark teal panels, bronze frames, teal highlight)
        private static readonly Color Ivory = SocialBoardShell.Ivory;
        private static readonly Color DimText = new Color(0.70f, 0.72f, 0.68f, 1f);
        private static readonly Color Ground = new Color(0.030f, 0.055f, 0.065f, 1f);
        private static readonly Color PanelFill = new Color(0.040f, 0.082f, 0.095f, 1f);
        private static readonly Color RowFill = new Color(0.052f, 0.098f, 0.112f, 1f);
        private static readonly Color RowSelected = new Color(0.062f, 0.230f, 0.245f, 1f);
        private static readonly Color Bronze = new Color(0.62f, 0.48f, 0.27f, 1f);
        private static readonly Color BronzeDim = new Color(0.36f, 0.29f, 0.18f, 1f);
        private static readonly Color Teal = new Color(0.22f, 0.80f, 0.72f, 1f);
        private static readonly Color NavIdle = new Color(0f, 0f, 0f, 0.004f);      // not fully clear: a fully transparent mesh is culled and would take no tap
        private const string K = Guild3D.Friends;
        private const float RowW = 1022f, RowH = 88f, RowPitch = 96f, ViewportH = 684f;
        private static readonly string[] ReviewFigs = { "elven_high_lord", "castle_lady", "conquistador", "barbarian", "elfangel", "dragon_helm_warrior", "druid", "cleric" };

        // ---------------------------------------------------------------- build (one time)
        private void BuildUI()
        {
            TeardownUI();
            _cts = new CancellationTokenSource();
            _rowRefs.Clear();
            _page = Page.Friends; _filter = string.Empty;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            Canvas canvas = UISharedFoundation.CreateScreenCanvas(CanvasName, new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            CinzelScreenSkin.Attach(_canvasObj); // MS-24: Cinzel face, 22 px floor
            canvas.sortingOrder = 12;
            Transform root = _canvasObj.transform;

            Image backing = Box(root, "BackgroundBacking", 0f, 0f, 1920f, 1080f, Ground);
            UISharedFoundation.StretchFull(backing.rectTransform);
            Box(root, "BottomBar", 0f, 962f, 1920f, 118f, new Color(0.016f, 0.032f, 0.038f, 1f));
            Box(root, "TopLine", 0f, 128f, 1920f, 3f, Bronze);
            Box(root, "BottomLine", 0f, 962f, 1920f, 3f, Bronze);
            Image gem = Box(root, "BottomGem", 940f, 990f, 40f, 40f, Teal); gem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            gem.color = new Color(Teal.r, Teal.g, Teal.b, 0.9f);

            BuildHeader();
            BuildNav();
            BuildRosterFrame();
            BuildComposer();
            BuildFindPage();
            BuildProfileShell();
            BuildBottomBar();
            ApplySocialBodyFont();
            UiMotionKit.AddPress(_canvasObj.transform);
            UiMotionKit.AddPopIn(_canvasObj);
#if MOD_DEMO_DATA
            MyriadOfDragons.Metagame.DemoData.DemoDataTag.AttachIfDemo(_canvasObj.transform, _gateway is MyriadOfDragons.Metagame.DemoData.IDemoDataSource);
#endif
            FitToSocialDrawerHost("FriendsHeader", "Title");
            Render();
            _ = RefreshFriendsAsync();
        }

        private void ApplySocialBodyFont()
        {
            foreach (Text text in _canvasObj.GetComponentsInChildren<Text>(true))
            {
                if (text == null || text.name == "Title") continue;
                text.font = text.fontStyle == FontStyle.Bold || text.fontStyle == FontStyle.BoldAndItalic ? BodyFont.SemiBold() : BodyFont.Regular();
            }
        }

        /// <summary>Hosted in the Social drawer: the drawer owns the CHAT / MAIL / FRIENDS strip above this screen. Only the sorting order changes here.</summary>
        private void FitToSocialDrawerHost(string headerName, string titleName)
        {
            GameObject drawer = GameObject.Find("SocialDrawer");
            if (drawer == null || drawer.GetComponent<Canvas>() == null || _canvasObj == null) return;
            _canvasObj.GetComponent<Canvas>().sortingOrder = 22;
        }

        // ---------------------------------------------------------------- small builders
        private static Image Box(Transform parent, string name, float x, float y, float w, float h, Color c, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Guild3D.PlaceTopLeft((RectTransform)go.transform, x, y, w, h);
            Image im = go.GetComponent<Image>();
            im.color = c; im.raycastTarget = raycast;
            return im;
        }

        /// <summary>A thin bronze frame: four bars under a child named Frame (an Outline would stack the translucent panel into a slab).</summary>
        private static Image[] Frame(Image host, Color c, float t)
        {
            var holder = new GameObject("Frame", typeof(RectTransform));
            holder.transform.SetParent(host.transform, false);
            UISharedFoundation.StretchFull((RectTransform)holder.transform);
            var bars = new Image[4];
            for (int side = 0; side < 4; side++)
            {
                var bar = new GameObject("Bar" + side, typeof(RectTransform), typeof(Image));
                bar.transform.SetParent(holder.transform, false);
                RectTransform r = (RectTransform)bar.transform;
                switch (side)
                {
                    case 0: r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(0.5f, 1f); r.sizeDelta = new Vector2(0f, t); break;
                    case 1: r.anchorMin = new Vector2(0f, 0f); r.anchorMax = new Vector2(1f, 0f); r.pivot = new Vector2(0.5f, 0f); r.sizeDelta = new Vector2(0f, t); break;
                    case 2: r.anchorMin = new Vector2(0f, 0f); r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 0.5f); r.sizeDelta = new Vector2(t, 0f); break;
                    default: r.anchorMin = new Vector2(1f, 0f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(1f, 0.5f); r.sizeDelta = new Vector2(t, 0f); break;
                }
                r.anchoredPosition = Vector2.zero;
                bars[side] = bar.GetComponent<Image>(); bars[side].color = c; bars[side].raycastTarget = false;
            }
            return bars;
        }

        private static Sprite _disc;
        private static Sprite Disc()
        {
            if (_disc != null) return _disc;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n * 0.5f - d)));
                }
            tex.Apply();
            _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            _disc.hideFlags = HideFlags.HideAndDontSave;
            return _disc;
        }

        private static Sprite _navGradient;
        private static Sprite NavGradient()
        {
            if (_navGradient != null) return _navGradient;
            const int w = 128;
            var tex = new Texture2D(w, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                float a = Mathf.Lerp(1f, 0.18f, t);
                for (int y = 0; y < 2; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            _navGradient = Sprite.Create(tex, new Rect(0, 0, w, 2), new Vector2(0.5f, 0.5f), 100f);
            _navGradient.hideFlags = HideFlags.HideAndDontSave;
            return _navGradient;
        }

        private static readonly Color NavSelectedFill = new Color(0.010f, 0.200f, 0.210f, 1f);
        private static readonly Color NavSelectedText = new Color(0.38f, 0.89f, 0.84f, 1f);

        private static Image Dot(Transform parent, string name, float x, float y, float d, Color c)
        {
            Image im = Box(parent, name, x, y, d, d, c);
            im.sprite = Disc();
            return im;
        }

        /// <summary>A bronze-framed pill button with its label; the primary one wears the teal fill.</summary>
        private static Button Pill(Transform parent, string name, string label, float x, float y, float w, float h, bool primary, UnityAction onClick, Color? fill = null)
        {
            Color bg = fill ?? (primary ? new Color(0.07f, 0.34f, 0.34f, 1f) : new Color(0.06f, 0.115f, 0.13f, 1f));
            Image img = Box(parent, name, x, y, w, h, bg, true);
            Frame(img, primary ? Teal : Bronze, 2f);
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = b.colors; cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f); cb.fadeDuration = 0.05f; b.colors = cb;
            if (onClick != null) b.onClick.AddListener(onClick);
            Text t = Guild3D.Label(img.transform, "Text", label, 6f, 0f, w - 12f, h, 24, primary ? Color.white : Ivory, true, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextMinSize = 16;
            return b;
        }

        private static Image Icon(Transform parent, string name, string sprite, float x, float y, float size)
        {
            Image im = Box(parent, name, x, y, size, size, Color.white);
            im.sprite = Resources.Load<Sprite>("UI/FriendsV1/" + sprite);
            im.preserveAspect = true;
            if (im.sprite == null) im.color = Color.clear;
            return im;
        }

        private static void Kill(GameObject go)
        {
            if (go == null) return;
            go.name += "_old"; go.SetActive(false);
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        private static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Kill(t.GetChild(i).gameObject);
        }

        private static InputField Field(Transform parent, string name, string hint, float x, float y, float w, float h)
        {
            InputField input = UISharedFoundation.CreateInputField(parent, name, hint, Ivory, new Vector2(w, h), 24);
            Guild3D.PlaceTopLeft((RectTransform)input.transform, x, y, w, h);
            Image bg = input.GetComponent<Image>(); bg.color = new Color(0.02f, 0.04f, 0.05f, 1f);
            Frame(bg, BronzeDim, 2f);
            foreach (Text t in input.GetComponentsInChildren<Text>(true)) { t.fontSize = 26; t.resizeTextForBestFit = false; }
            input.textComponent.rectTransform.offsetMin = new Vector2(20f, 0f); input.textComponent.rectTransform.offsetMax = new Vector2(-16f, 0f);
            ((Text)input.placeholder).rectTransform.offsetMin = new Vector2(20f, 0f); ((Text)input.placeholder).rectTransform.offsetMax = new Vector2(-16f, 0f);
            return input;
        }

        // ---------------------------------------------------------------- header, nav, roster frame, composer, find page, profile shell, bottom bar
        private void BuildHeader()
        {
            GameObject builtCanvas = _canvasObj;
            var hostGo = new GameObject("FriendsHeader", typeof(RectTransform));
            hostGo.transform.SetParent(_canvasObj.transform, false);
            Transform host = hostGo.transform;
            GuildKit.Place((RectTransform)host, 48f, 32f, 1824f, 88f);
            UiBackButton.Create(host, () => CloseScreen(builtCanvas), "Btn_Back").GetComponent<RectTransform>().anchoredPosition = Vector2.zero; // host's corner is canvas (48,32)
        }

        private void CloseScreen(GameObject builtCanvas)
        {
            // A Back tap on a canvas that was already torn down must not run Back again.
            if (_canvasObj == null || _canvasObj != builtCanvas) return;
            TeardownUI();
            _onBack?.Invoke();
        }

        private void BuildNav()
        {
            Transform root = _canvasObj.transform;
            Image panel = Box(root, "NavPanel", 16f, 150f, 346f, 800f, new Color(0.012f, 0.043f, 0.067f, 1f));
            Frame(panel, BronzeDim, 2f);
            string[] labels =
            {
                StringTable.T("friendspresenter.nav_friends", "Friends"),
                StringTable.T("friendspresenter.nav_find", "Find Player"),
                StringTable.T("friendspresenter.nav_requests", "Requests"),
            };
            string[] icons = { "icon_rel_friend", "icon_action_profile", "icon_rel_incoming" };
            string[] ids = { "Btn_Nav_Friends", "Btn_Nav_Find", "Btn_Nav_Requests" };
            for (int i = 0; i < 3; i++)
            {
                int page = i;
                Image bg = Box(root, ids[i], 24f, 162f + i * 112f, 330f, 104f, NavIdle, true);
                Button b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = bg; b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => SelectPage((Page)page));
                bg.sprite = NavGradient();
                _navBg[i] = bg;
                Box(bg.transform, "SelTop", 0f, 0f, 330f, 2f, Teal).gameObject.SetActive(false);
                Box(bg.transform, "SelBottom", 0f, 102f, 330f, 2f, Teal).gameObject.SetActive(false);
                Box(bg.transform, "Rule", 6f, 102f, 318f, 2f, BronzeDim);
                Icon(bg.transform, "Icon", icons[i], 14f, 16f, 72f);
                _navLabel[i] = Guild3D.Label(bg.transform, "Text", labels[i], 100f, 22f, 214f, 60f, 32, Ivory, false, TextAnchor.MiddleLeft);
                _navLabel[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            _navBadge = Dot(_navBg[2].transform, "Badge", 276f, 4f, 40f, new Color(0.74f, 0.16f, 0.14f, 1f)).gameObject;
            _navBadgeText = Guild3D.Label(_navBadge.transform, "Text", "0", 0f, 0f, 40f, 40f, 22, Color.white, true, TextAnchor.MiddleCenter);
            _friendsCountText = Guild3D.Label(root, "FriendsCount", StringTable.F("friendspresenter.friends_435", "Friends  {0} / 50", 0), 36f, 872f, 310f, 56f, 26, Teal, true, TextAnchor.MiddleLeft);
        }

        private void BuildRosterFrame()
        {
            Transform root = _canvasObj.transform;
            Image frame = Box(root, "RosterPanel", 386f, 150f, 1038f, 700f, PanelFill);
            Frame(frame, BronzeDim, 2f);

            var list = new GameObject("FriendsList", typeof(RectTransform), typeof(RectMask2D), typeof(Image), typeof(ScrollRect));
            list.transform.SetParent(root, false);
            Guild3D.PlaceTopLeft((RectTransform)list.transform, 394f, 156f, RowW, ViewportH);
            _rosterViewport = (RectTransform)list.transform;
            Image hit = list.GetComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0.001f); hit.raycastTarget = true;
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(list.transform, false);
            _rosterContent = (RectTransform)content.transform;
            _rosterContent.anchorMin = new Vector2(0f, 1f); _rosterContent.anchorMax = new Vector2(1f, 1f); _rosterContent.pivot = new Vector2(0.5f, 1f);
            _rosterContent.anchoredPosition = Vector2.zero; _rosterContent.sizeDelta = new Vector2(0f, ViewportH);
            ScrollRect sr = list.GetComponent<ScrollRect>();
            sr.viewport = _rosterViewport; sr.content = _rosterContent; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.inertia = true; sr.scrollSensitivity = 60f;
        }

        private void BuildComposer()
        {
            Image bar = Box(_canvasObj.transform, "SearchBar", 394f, 858f, 1022f, 90f, new Color(0.03f, 0.06f, 0.07f, 1f));
            _composer = bar.gameObject;
            Frame(bar, BronzeDim, 2f);
            Button plus = Pill(bar.transform, "Btn_FindShortcut", "+", 10f, 10f, 70f, 70f, false, () => SelectPage(Page.Find));
            Text plusText = plus.GetComponentInChildren<Text>(true); plusText.resizeTextMaxSize = 44; plusText.fontSize = 44;
            _searchInput = Field(bar.transform, "FriendsSearch", StringTable.T("friendspresenter.search", "Search friends"), 92f, 10f, 770f, 70f);
            _searchInput.onValueChanged.AddListener(v => { _filter = v ?? string.Empty; RenderRoster(); });
            Pill(bar.transform, "Btn_Search", StringTable.T("friendspresenter.search_go", "SEARCH"), 874f, 10f, 138f, 70f, false, () => { _filter = _searchInput.text ?? string.Empty; RenderRoster(); });
        }

        private void BuildFindPage()
        {
            var go = new GameObject("FindPlayerPage", typeof(RectTransform));
            go.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)go.transform);
            _findRoot = go;
            Transform r = go.transform;
            Image panel = Box(r, "FindPanel", 394f, 158f, 1022f, 684f, PanelFill);
            Frame(panel, BronzeDim, 2f);
            Guild3D.Label(r, "FindTitle", StringTable.T("friendspresenter.nav_find", "Find Player"), 440f, 200f, 930f, 56f, 38, Guild3D.Gold, true, TextAnchor.MiddleLeft);
            Text hint = Guild3D.Label(r, "FindHint", StringTable.T("friendspresenter.find_hint", "Type a player name or #1234, then press ADD to send a friend request."), 440f, 268f, 930f, 80f, 24, DimText, false, TextAnchor.UpperLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            _addInput = Field(r, "AddField", StringTable.T("friendspresenter.enter_player_name_or_1234", "Enter player name or #1234"), 440f, 380f, 700f, 84f);
            Pill(r, "Btn_AddFriend", StringTable.T("friendspresenter.add", "ADD"), 1160f, 380f, 220f, 84f, true, () => { _ = AddFromFieldAsync(_addInput.text); });
            go.SetActive(false);
        }

        private void BuildProfileShell()
        {
            var drawer = new GameObject("ProfileDrawer", typeof(RectTransform));
            drawer.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull((RectTransform)drawer.transform);
            _profileRoot = (RectTransform)drawer.transform;
            Image panel = Box(drawer.transform, "ProfilePanel", 1442f, 150f, 458f, 800f, new Color(0.028f, 0.056f, 0.066f, 1f));
            Frame(panel, Bronze, 2f);
            var body = new GameObject("ProfileBody", typeof(RectTransform));
            body.transform.SetParent(drawer.transform, false);
            UISharedFoundation.StretchFull((RectTransform)body.transform);
            _profileBody = (RectTransform)body.transform;
        }

        private void BuildBottomBar()
        {
            Transform root = _canvasObj.transform;
            _statusText = Guild3D.Label(root, "StatusLine", string.Empty, 40f, 978f, 860f, 64f, 24, Ivory, false, TextAnchor.MiddleLeft);
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap; _statusText.verticalOverflow = VerticalWrapMode.Truncate;
            _statusText.resizeTextMinSize = 18;
            GameObject builtCanvas = _canvasObj;
            Button close = Pill(root, "Btn_Close", StringTable.T("friendspresenter.close", "CLOSE"), 1596f, 976f, 276f, 86f, false, () => CloseScreen(builtCanvas), new Color(0.24f, 0.07f, 0.07f, 1f));
            close.GetComponent<Image>().raycastTarget = true;
        }

        // ---------------------------------------------------------------- render (from the data)
        private List<FriendSummaryDto> Accepted() => _friends.Where(f => f != null && f.status == "Accepted").ToList();
        private List<FriendSummaryDto> Requests() => _friends.Where(f => f != null && f.status != "Accepted").OrderBy(f => f.isOutgoingRequest).ToList();
        private int IncomingCount() => _friends.Count(f => f != null && f.status != "Accepted" && !f.isOutgoingRequest);

        private void SelectPage(Page page)
        {
            _page = page;
            Render();
        }

        private void Render()
        {
            if (_canvasObj == null) return;
            for (int i = 0; i < 3; i++)
            {
                bool on = (int)_page == i;
                if (_navBg[i] != null) _navBg[i].color = on ? NavSelectedFill : NavIdle;
                if (_navBg[i] != null)
                {
                    Transform selTop = _navBg[i].transform.Find("SelTop"); if (selTop != null) selTop.gameObject.SetActive(on);
                    Transform selBottom = _navBg[i].transform.Find("SelBottom"); if (selBottom != null) selBottom.gameObject.SetActive(on);
                }
                if (_navLabel[i] != null) _navLabel[i].color = on ? NavSelectedText : Ivory;
            }
            int incoming = IncomingCount();
            if (_navBadge != null) { _navBadge.SetActive(incoming > 0); _navBadgeText.text = incoming.ToString(); }
            int accepted = _friends.Count(f => f != null && f.status == "Accepted");
            if (_friendsCountText != null)
                _friendsCountText.text = accepted <= FriendCap ? StringTable.F("friendspresenter.friends_435", "Friends  {0} / 50", accepted) : StringTable.F("friendspresenter.friends_n", "Friends  {0}", accepted);
            bool roster = _page != Page.Find;
            if (_rosterViewport != null) _rosterViewport.gameObject.SetActive(roster);
            if (_composer != null) _composer.SetActive(_page == Page.Friends);
            if (_findRoot != null) _findRoot.SetActive(_page == Page.Find);
            RenderRoster();
            RenderProfile();
        }

        private void RenderRoster()
        {
            if (_rosterContent == null) return;
            ClearChildren(_rosterContent);
            _rowRefs.Clear();
            if (_page == Page.Find) return;
            List<FriendSummaryDto> list = _page == Page.Friends ? Accepted() : Requests();
            if (_page == Page.Friends && !string.IsNullOrWhiteSpace(_filter))
            {
                string f = _filter.Trim();
                list = list.Where(x => x.counterpartAliasId != null && x.counterpartAliasId.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }
            _rosterContent.sizeDelta = new Vector2(0f, Mathf.Max(ViewportH, list.Count * RowPitch));
            if (list.Count == 0)
            {
                string title = _page == Page.Requests ? StringTable.T("friendspresenter.no_requests", "No friend requests.") : StringTable.T("sandbox.friends.empty", "No friends to show.");
                string sub = _page == Page.Requests ? StringTable.T("friendspresenter.requests_arrive_here", "Requests you receive will appear here.") : StringTable.T("friendspresenter.friends_you_add_will_appear_here", "Friends you add will appear here.");
                Guild3D.Label(_rosterContent, "EmptyTitle", title, 40f, 230f, RowW - 80f, 60f, 36, Ivory, true, TextAnchor.MiddleCenter);
                Guild3D.Label(_rosterContent, "EmptySub", sub, 40f, 300f, RowW - 80f, 50f, 24, DimText, false, TextAnchor.MiddleCenter);
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (_page == Page.Friends) BuildFriendRow(i, list[i]); else BuildRequestRow(i, list[i]);
            }
            ApplyRowSelection();
            ApplySocialBodyFontTo(_rosterContent);
        }

        private void ApplySocialBodyFontTo(Transform t)
        {
            foreach (Text text in t.GetComponentsInChildren<Text>(true))
                text.font = text.fontStyle == FontStyle.Bold || text.fontStyle == FontStyle.BoldAndItalic ? BodyFont.SemiBold() : BodyFont.Regular();
        }

        private static int FigIndex(string id)
        {
            int h = 7;
            foreach (char c in id ?? string.Empty) h = h * 31 + c;
            return (h & 0x7fffffff) % ReviewFigs.Length;
        }

        private static string SinceText(FriendSummaryDto f) =>
            f.createdUtcMs > 0 ? StringTable.F("friendspresenter.since_short", "Since {0}", DateTimeOffset.FromUnixTimeMilliseconds(f.createdUtcMs).UtcDateTime.ToString("MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)) : string.Empty;

        private static void Portrait(Transform parent, string id, float x, float y, float size, int fontSize)
        {
            Sprite fig = Resources.Load<Sprite>("UI/Standees/Figures3D/" + ReviewFigs[FigIndex(id)]);
            if (fig != null) { Image pi = Box(parent, "Portrait", x, y, size, size, Color.white); pi.sprite = fig; pi.preserveAspect = true; return; }
            Guild3D.Label(parent, "InitialBadge", string.IsNullOrEmpty(id) ? "?" : id.Substring(0, 1).ToUpperInvariant(), x, y, size, size, fontSize, Guild3D.Gold, true, TextAnchor.MiddleCenter);
        }

        private void AddAvatar(Transform row, string id)
        {
            Guild3D.Piece(row, "RelIcon", K, "Avatar_Small_Socket", 22f, 8f, 72f, 72f);      // the socket first, the portrait inside its opening
            Portrait(row, id, 36f, 22f, 44f, 26);
        }

        private void BuildFriendRow(int i, FriendSummaryDto f)
        {
            string id = f.counterpartAliasId;
            Image bg = Box(_rosterContent, "FriendRow_" + i, 0f, i * RowPitch, RowW, RowH, RowFill, true);
            Image[] frame = Frame(bg, BronzeDim, 2f);
            Button b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = bg; b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => SelectFriend(id));
            AddAvatar(bg.transform, id);
            Guild3D.Label(bg.transform, "DisplayName", id, 118f, 8f, 600f, 44f, 30, Ivory, true, TextAnchor.MiddleLeft);
            Guild3D.Label(bg.transform, "Since", SinceText(f), 118f, 50f, 420f, 30, 20, DimText, false, TextAnchor.MiddleLeft);
            Guild3D.Label(bg.transform, "GiftState", f.canGiftToday ? StringTable.T("friendspresenter.row_gift_ready", "Gift ready") : StringTable.T("friendspresenter.row_gift_sent", "Gift sent"), RowW - 330f, 28f, 230f, 32f, 22, f.canGiftToday ? new Color(0.62f, 0.96f, 0.90f, 1f) : DimText, false, TextAnchor.MiddleRight);
            Dot(bg.transform, "GiftDot", RowW - 74f, 28f, 32f, f.canGiftToday ? new Color(0.30f, 0.86f, 0.46f, 1f) : new Color(0.52f, 0.54f, 0.54f, 1f));
            _rowRefs.Add(new RowRef { Id = id, Bg = bg, Frame = frame });
        }

        private void BuildRequestRow(int i, FriendSummaryDto f)
        {
            string id = f.counterpartAliasId;
            Image bg = Box(_rosterContent, "RequestRow_" + i, 0f, i * RowPitch, RowW, RowH, RowFill, true);
            Image[] frame = Frame(bg, BronzeDim, 2f);
            _rowRefs.Add(new RowRef { Id = id, Bg = bg, Frame = frame });
            AddAvatar(bg.transform, id);
            Guild3D.Label(bg.transform, "Name", id, 118f, 8f, 480f, 44f, 30, Ivory, true, TextAnchor.MiddleLeft);
            Guild3D.Label(bg.transform, "Sub", f.isOutgoingRequest ? StringTable.T("friendspresenter.request_sent_label", "Request sent") : StringTable.T("friendspresenter.wants_to_be_your_friend", "Wants to be your friend"), 118f, 50f, 480f, 30f, 20, DimText, false, TextAnchor.MiddleLeft);
            if (f.isOutgoingRequest) return;
            Pill(bg.transform, "Btn_Accept_" + i, StringTable.T("friendspresenter.accept", "ACCEPT"), RowW - 400f, 14f, 184f, 60f, true, () => { _ = AcceptDemoAsync(id); });
            Pill(bg.transform, "Btn_Decline_" + i, StringTable.T("friendspresenter.decline", "DECLINE"), RowW - 206f, 14f, 184f, 60f, false, () => { _ = DeclineDemoAsync(id); });
        }

        private void SelectFriend(string id)
        {
            _selectedCounterpartId = id ?? string.Empty;
            ApplyRowSelection();
            RenderProfile();
            FriendSummaryDto f = _friends.FirstOrDefault(x => x != null && x.counterpartAliasId == id);
            if (f != null && f.status == "Accepted")
                SetStatus(f.canGiftToday ? StringTable.F("friendspresenter.selected_gift_ok", "Selected {0} — gift available", id) : StringTable.F("friendspresenter.selected_gift_sent", "Selected {0} — gift already sent today", id));
        }

        private void ApplyRowSelection()
        {
            foreach (RowRef r in _rowRefs)
            {
                if (r.Bg == null) continue;
                bool sel = !string.IsNullOrEmpty(_selectedCounterpartId) && r.Id == _selectedCounterpartId;
                r.Bg.color = sel ? RowSelected : RowFill;
                foreach (Image bar in r.Frame) if (bar != null) bar.color = sel ? Teal : BronzeDim;
            }
        }

        private void RenderProfile()
        {
            if (_profileBody == null) return;
            ClearChildren(_profileBody);
            Transform p = _profileBody;
            FriendSummaryDto f = _page == Page.Friends && !string.IsNullOrEmpty(_selectedCounterpartId)
                ? _friends.FirstOrDefault(x => x != null && x.status == "Accepted" && x.counterpartAliasId == _selectedCounterpartId) : null;
            if (f == null)
            {
                Icon(p, "EmptyIcon", "icon_rel_friend", 1561f, 290f, 220f);
                int accepted = _friends.Count(x => x != null && x.status == "Accepted");
                string head = _page == Page.Find ? StringTable.T("friendspresenter.nav_find", "Find Player")
                    : _page == Page.Requests ? StringTable.F("friendspresenter.friend_requests", "Friend Requests  {0}", IncomingCount())
                    : accepted == 0 ? StringTable.T("friendspresenter.no_friends_yet", "No friends yet") : StringTable.T("friendspresenter.select_a_friend", "Select a friend");
                Guild3D.Label(p, "ProfileEmpty", head, 1462f, 540f, 418f, 100f, 34, Ivory, true, TextAnchor.MiddleCenter);
                Guild3D.Label(p, "PublicSummary", MetagameShellProfileBinding.SelfIdentityLine(), 1462f, 650f, 418f, 60f, 22, DimText, false, TextAnchor.MiddleCenter);
                ApplySocialBodyFontTo(p);
                return;
            }
            string id = f.counterpartAliasId;
            Guild3D.Piece(p, "Ring", K, "Avatar_Large_Ring", 1561f, 172f, 220f, 220f);
            Portrait(p, id, 1561f + 58f, 172f + 58f, 104f, 48);
            Guild3D.Label(p, "Name", id, 1462f, 410f, 418f, 56f, 36, Guild3D.Gold, true, TextAnchor.MiddleCenter);
            string gift = f.canGiftToday ? StringTable.T("friendspresenter.detail_gift_ready", "Gift ready today") : StringTable.T("friendspresenter.detail_gift_sent", "Gift already sent today");
            string since = SinceText(f);
            Guild3D.Label(p, "PublicSummary", string.IsNullOrEmpty(since) ? gift : since + "\n" + gift, 1462f, 472f, 418f, 96f, 24, Ivory, false, TextAnchor.UpperCenter);
            Button giftBtn = Pill(p, "Btn_Gift", StringTable.T("friendspresenter.gift", "GIFT"), 1486f, 590f, 370f, 72f, true, () => { _ = SendGiftAsync(); });
            giftBtn.interactable = f.canGiftToday;
            Pill(p, "Btn_Visit", StringTable.T("friendspresenter.visit", "VISIT"), 1486f, 678f, 180f, 62f, false, () => SetStatus(StringTable.T("friendspresenter.visit_closed_beta", "Visiting is not available in the closed beta.")));
            Pill(p, "Btn_Message", StringTable.T("friendspresenter.message", "MESSAGE"), 1676f, 678f, 180f, 62f, false, () => OpenDemoMessage(f));
            Pill(p, "Btn_Remove", StringTable.T("friendspresenter.remove", "REMOVE"), 1486f, 752f, 180f, 62f, false, () => { _ = RemoveFriendAsync(f); });
            Pill(p, "Btn_Report", StringTable.T("friendspresenter.report", "REPORT"), 1676f, 752f, 180f, 62f, false, () => ReportBlockModal.Show(gameObject, id, null, null, id));
            ApplySocialBodyFontTo(p);
        }

        // ---------------------------------------------------------------- data
        private async Task<ListFriendsGatewayResult> RefreshFriendsAsync()
        {
            SetStatus(StringTable.T("friendspresenter.loading_friends", "Loading friends…"));
            try
            {
                ListFriendsGatewayResult result = await _gateway.ListFriendsAsync(Token).ConfigureAwait(true);
                if (_canvasObj == null || _cts == null || _cts.IsCancellationRequested)
                    return result ?? new ListFriendsGatewayResult { errorCode = "CANCELLED" };
                _friends = result != null && result.success && result.friends != null
                    ? MyriadOfDragons.Social.BlockedPlayers.Visible(result.friends, f => f != null ? f.counterpartAliasId : null)      // MT-24: blocked players are hidden
                    : new List<FriendSummaryDto>();
                _friends.RemoveAll(friend => friend == null);
                if (!string.IsNullOrEmpty(_selectedCounterpartId) && !_friends.Any(x => x.counterpartAliasId == _selectedCounterpartId && x.status == "Accepted")) _selectedCounterpartId = string.Empty;
                Render();

                if (result == null)
                {
                    Debug.LogWarning("[Friends] List friends returned no response.");
                    SetStatus(ServiceStatusCopy.Unavailable);
                    ShowRetry(true);
                }
                else if (!result.success)
                {
                    Debug.LogWarning($"[Friends] List friends failed: errorCode={result.errorCode ?? "unknown"}.");
                    SetStatus(ServiceStatusCopy.Unavailable);
                    ShowRetry(true);
                }
                else
                {
                    SetStatus(string.Empty);      // the roster count already shows in the menu; no floating status line
                    ShowRetry(false);
                }

                return result;
            }
            catch (System.Exception ex)
            {
                if (ex is System.OperationCanceledException)
                    return new ListFriendsGatewayResult { errorCode = StringTable.T("friendspresenter.cancelled", "CANCELLED") };
                Debug.LogWarning($"[Friends] List friends threw {ex.GetType().Name}: {ex.Message}");
                SetStatus(ServiceStatusCopy.Unavailable);
                return new ListFriendsGatewayResult { errorCode = "CLIENT_EXCEPTION" };
            }
        }

        /// <summary>The neutral TRY AGAIN plate while the list cannot be read; it asks again and the list returns when the gateway answers.</summary>
        private void ShowRetry(bool show)
        {
            if (_canvasObj == null) return;
            Transform t = _canvasObj.transform.Find("Btn_Retry");
            if (t == null && show) t = OfflineRetryState.AddRetryButton(_canvasObj.transform, 1500f, 20f, 260f, () => { ShowRetry(false); _ = RefreshFriendsAsync(); }).transform;
            if (t != null) t.gameObject.SetActive(show);
        }

        private async Task<GiftGatewayResult> SendGiftAsync()
        {
            if (string.IsNullOrWhiteSpace(_selectedCounterpartId))
            {
                SetStatus(StringTable.T("friendspresenter.gift_no_friend_selected", "Gift: no friend selected."));
                return new GiftGatewayResult { errorCode = "INVALID_REQUEST" };
            }

            try
            {
                string target = _selectedCounterpartId;
                GiftGatewayResult result = await _gateway.SendDailyGiftAsync(target, Token).ConfigureAwait(true);
                if (_canvasObj == null) return result;
                if (result != null && result.success)
                {
                    await RefreshFriendsAsync().ConfigureAwait(true);      // the friend's row and profile now read "gift sent"
                    SetStatus($"Gift sent to {target}.");
                }
                else
                {
                    Debug.LogWarning($"[Friends] Send gift failed: errorCode={result?.errorCode ?? "unknown"}.");
                    SetStatus(ServiceStatusCopy.Unavailable);
                }
                return result;
            }
            catch (System.Exception ex)
            {
                if (ex is System.OperationCanceledException)
                    return new GiftGatewayResult { errorCode = StringTable.T("friendspresenter.cancelled", "CANCELLED") };
                Debug.LogWarning($"[Friends] Send gift threw {ex.GetType().Name}: {ex.Message}");
                SetStatus(ServiceStatusCopy.Unavailable);
                return new GiftGatewayResult { errorCode = "CLIENT_EXCEPTION" };
            }
        }

        private async Task RemoveFriendAsync(FriendSummaryDto friend)
        {
            if (friend == null) return;
            try
            {
                FriendGatewayResult r = await _gateway.RemoveFriendAsync(friend.counterpartAliasId, Token).ConfigureAwait(true);
                if (_canvasObj == null) return;
                if (r == null || !r.success) { SetStatus(ServiceStatusCopy.Unavailable); return; }
                _selectedCounterpartId = string.Empty;
                await RefreshFriendsAsync().ConfigureAwait(true);
                SetStatus(StringTable.T("friendspresenter.removed_demo", "Friend removed."));
            }
            catch (System.OperationCanceledException) { }
            catch (System.Exception)
            {
                if (_canvasObj != null) SetStatus(ServiceStatusCopy.Unavailable);
            }
        }

        private void OpenDemoMessage(FriendSummaryDto friend)
        {
            if (friend == null) return;
            TeardownUI();
            ChatSocialPresenter chat = gameObject.GetComponent<ChatSocialPresenter>();
            if (chat == null) chat = gameObject.AddComponent<ChatSocialPresenter>();
            chat.Initialize(_onBack, null, friend.counterpartAliasId);
        }

        public const string AddFailedCopy = "We couldn't send that request right now. Please try again later.";

        /// <summary>ADD: sends the request through the gateway and says so only when the server accepted it; any other answer shows one neutral line and changes nothing.</summary>
        private async Task AddFromFieldAsync(string target)
        {
            target = (target ?? string.Empty).Trim();
            if (target.Length == 0) return;
            FriendGatewayResult r = null;
            try { r = await _gateway.AddFriendAsync(target, Token).ConfigureAwait(true); } catch (System.Exception) { }
            if (_canvasObj == null) return;
            if (r != null && r.success)
            {
                if (_addInput != null) _addInput.text = string.Empty;
                await RefreshFriendsAsync();
            }
            SetStatus(r != null && r.success ? StringTable.T("friendspresenter.request_sent", "Request sent.") : AddFailedCopy);
        }

        private async Task AcceptDemoAsync(string id) { await ResolveRequestAsync(id, true); }
        private async Task DeclineDemoAsync(string id) { await ResolveRequestAsync(id, false); }

        private async Task ResolveRequestAsync(string id, bool accept)
        {
            try
            {
                FriendGatewayResult result = accept
                    ? await _gateway.AcceptFriendAsync(id, Token).ConfigureAwait(true)
                    : await _gateway.DeclineFriendAsync(id, Token).ConfigureAwait(true);
                if (_canvasObj == null) return;
                if (result == null || !result.success)
                {
                    SetStatus(ServiceStatusCopy.Unavailable);
                    return;
                }
                await RefreshFriendsAsync().ConfigureAwait(true);
            }
            catch (System.OperationCanceledException) { }
            catch (System.Exception)
            {
                if (_canvasObj != null) SetStatus(ServiceStatusCopy.Unavailable);
            }
        }

        private CancellationToken Token => _cts != null ? _cts.Token : CancellationToken.None;

        private async Task<FriendGatewayResult> SendAddFriendAsync()
        {
            string targetAccountId = (_pendingAddFriendTarget ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(targetAccountId))
            {
                SetStatus(StringTable.T("friendspresenter.add_friend_type_an_account_id_first", "Add friend: type an account id first."));
                return new FriendGatewayResult { errorCode = "INVALID_REQUEST" };
            }

            try
            {
                FriendGatewayResult result = await _gateway.AddFriendAsync(targetAccountId, Token).ConfigureAwait(true);
                if (result != null && result.success)
                {
                    SetStatus($"Request sent to {targetAccountId}.");
                    _pendingAddFriendTarget = string.Empty;
                    await RefreshFriendsAsync().ConfigureAwait(true);
                }
                else
                {
                    Debug.LogWarning($"[Friends] Add friend failed: errorCode={result?.errorCode ?? "unknown"}.");
                    SetStatus(ServiceStatusCopy.Unavailable);
                }

                return result;
            }
            catch (System.Exception ex)
            {
                if (ex is System.OperationCanceledException)
                    return new FriendGatewayResult { errorCode = StringTable.T("friendspresenter.cancelled", "CANCELLED") };
                Debug.LogWarning($"[Friends] Add friend threw {ex.GetType().Name}: {ex.Message}");
                SetStatus(ServiceStatusCopy.Unavailable);
                return new FriendGatewayResult { errorCode = "CLIENT_EXCEPTION" };
            }
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
                // The OpenValues diagnostic is mapped to its short player-facing form: the ActionResult Message carries the full StatusNote
                // when values are not locked, which overflows this band.
                _statusText.text = message == FriendsOpenValues.StatusNote
                    ? FriendsOpenValues.PlayerStatus
                    : (message ?? string.Empty);
        }

        public void TeardownUI()
        {
            if (_cts != null)
            {
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }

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
