using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-484: the one rule for "may the Home take a tap right now". Plain logic: the gate is CLOSED while any full-screen page, popup or overlay is open (counted by name, so opening the same page twice is one and a page on top of a page is two),
    /// and OPEN again only when the last one closes. When closed the Home canvases' raycasters are off, the Home 3D building pick is ignored and the Home bubbles cannot be pressed.
    /// </summary>
    public sealed class HomeInputGate
    {
        public static readonly HomeInputGate Shared = new HomeInputGate();

        private readonly HashSet<string> _open = new HashSet<string>();
        public int OpenCount => _open.Count;
        public bool IsClosed => _open.Count > 0;
        public string OpenPageName
        {
            get
            {
                foreach (string page in _open) return page;
                return "none";
            }
        }

        public void SetOpen(string page, bool open)
        {
            if (string.IsNullOrEmpty(page)) return;
            if (open) _open.Add(page); else _open.Remove(page);
        }

        /// <summary>Replaces the whole set (the driver's poll): everything not in <paramref name="openPages"/> is closed.</summary>
        public void Sync(IEnumerable<string> openPages)
        {
            _open.Clear();
            if (openPages != null) foreach (string p in openPages) if (!string.IsNullOrEmpty(p)) _open.Add(p);
        }

        public bool IsOpen(string page) => _open.Contains(page);
        public void Reset() { _open.Clear(); }

        /// <summary>A tap on the Home is dropped when the gate is closed, a page is open (the older guard) or the pointer was over UI.</summary>
        public static bool BlocksHomeTap(bool gateClosed, bool pageGuard, bool pointerOverUi) => gateClosed || pageGuard || pointerOverUi;

        /// <summary>The canvases that make up a page, popup or overlay on top of the Home (the same list the Home uses to decide that a screen is open), plus the ones the Home list does not carry.</summary>
        public static readonly string[] PageCanvasNames =
        {
            "CampaignMapCanvas", "ShopCanvas", "DeckBuilderCanvas", "CollectionCanvas", "AvatarCanvas", "EmpireExpeditionCanvas", "BattlePassCanvas", "DailyLoginQuestsCanvas", "EventsCanvas",
            "EmpireBuildingDetailCanvas", "BazaarCanvas", "GuildHallEntryCanvas", "GuildSocialActionsCanvas", "GuildExpeditionCanvas", "ChatSocialCanvas", "MemoryExpeditionCanvas", "MailInboxCanvas", "FriendsCanvas",
            "VipSubscriptionCanvas", "PermitWeekKeyCanvas", "SpellLoadoutPickerCanvas", "TacticalPuzzleCanvas", "SoloCircuitCanvas", "SettingsCanvas", "Cc10FrontierCanvas", "StoryCanvas", "GuildHallManagementCanvas",
        };

        /// <summary>The Home's own canvases whose raycaster the gate switches.</summary>
        public static readonly string[] HomeCanvasNames = { "EmpireCanvas", "HomeTags" };

        public const string ShieldName = "HomeInputShield";
    }

    /// <summary>CR-484: polls the scene a few times a second, feeds <see cref="HomeInputGate.Shared"/>, switches the Home raycasters and gives every page canvas a full-rect, invisible, raycast-target shield so a tap the page does not use can never reach the Home underneath.</summary>
    public sealed class HomeInputGateDriver : MonoBehaviour
    {
        public const float PollSeconds = 0.2f;
        private float _next;
        private readonly List<string> _openNow = new List<string>();

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + PollSeconds;
            Poll();
        }

        public void Poll()
        {
            _openNow.Clear();
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.gameObject.activeInHierarchy || c.name == null) continue;
                if (!IsFullScreenPage(c.name)) continue;
                _openNow.Add(c.name);
                EnsureShield(c);
            }
            if (GameBootstrap.Instance != null && GameBootstrap.Instance.BattleCanvasVisibleForTests) _openNow.Add("Battle");
            HomeInputGate.Shared.Sync(_openNow);
            bool allowHome = !HomeInputGate.Shared.IsClosed;
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || System.Array.IndexOf(HomeInputGate.HomeCanvasNames, c.name) < 0) continue;
                GraphicRaycaster gr = c.GetComponent<GraphicRaycaster>();
                if (gr != null && gr.enabled != allowHome) gr.enabled = allowHome;
            }
        }

        private static bool IsFullScreenPage(string name)
        {
            if (System.Array.IndexOf(HomeInputGate.PageCanvasNames, name) >= 0) return true;
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("Story", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Campaign", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Chapter", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Result", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>A full-rect Image with alpha 0 that takes raycasts, first child of the page canvas (behind the page's own pieces, in front of everything on lower canvases).</summary>
        private static void EnsureShield(Canvas page)
        {
            if (page.transform.Find(HomeInputGate.ShieldName) != null) return;
            var go = new GameObject(HomeInputGate.ShieldName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(page.transform, false); go.transform.SetAsFirstSibling();
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            Image im = go.GetComponent<Image>(); im.color = new Color(0f, 0f, 0f, 0f); im.raycastTarget = true;
        }
    }
}
