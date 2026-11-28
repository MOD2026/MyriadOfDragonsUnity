using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-55 (D101): a generated avatar until the server sends real ones: the first letter of the alias on a disc whose colour comes from a hash of the alias.
    /// The letter and colour are pure functions of the alias (testable); the disc is a procedural circle sprite. No Save or server field.</summary>
    public static class InitialBadge
    {
        private static Sprite _disc;

        /// <summary>The first letter (upper-case) of the alias, "?" for an empty alias.</summary>
        public static string LetterFor(string alias)
        {
            if (string.IsNullOrWhiteSpace(alias)) return "?";
            foreach (char c in alias) if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();
            return "?";
        }

        /// <summary>A stable 32-bit hash of the alias (djb2; string.GetHashCode is not stable between runs).</summary>
        public static uint HashOf(string alias)
        {
            uint h = 5381;
            if (alias != null) foreach (char c in alias) h = h * 33 + c;
            return h;
        }

        /// <summary>The disc colour: a hue from the hash with fixed saturation and value, so every badge is legible behind a white letter.</summary>
        public static Color ColorFor(string alias) => Color.HSVToRGB((HashOf(alias) % 360u) / 360f, 0.5f, 0.62f);

        public static Sprite DiscSprite()
        {
            if (_disc != null) return _disc;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float r = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 1f)));
                }
            tex.Apply();
            _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _disc;
        }

        /// <summary>Builds the badge as a child of <paramref name="parent"/> (top-left anchored at <paramref name="position"/>, <paramref name="size"/> square); non-raycast.</summary>
        public static GameObject Create(Transform parent, string alias, float size, Vector2 position)
        {
            GameObject go = new GameObject("InitialBadge", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
            r.sizeDelta = new Vector2(size, size); r.anchoredPosition = position;
            Image disc = go.GetComponent<Image>();
            disc.sprite = DiscSprite(); disc.color = ColorFor(alias); disc.raycastTarget = false;
            GameObject lg = new GameObject("Letter", typeof(RectTransform), typeof(Text));
            lg.transform.SetParent(go.transform, false);
            UISharedFoundation.StretchFull((RectTransform)lg.transform);
            Text t = lg.GetComponent<Text>();
            t.font = BodyFont.Bold(); t.text = LetterFor(alias); t.fontSize = Mathf.Max(22, Mathf.RoundToInt(size * 0.5f));
            t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.raycastTarget = false;
            return go;
        }
    }

    /// <summary>MS-55 (D101): per-channel unread state from a session-only last-seen marker (a static dictionary: nothing is saved). A channel is unread when its newest message
    /// arrived after the time the channel was last opened this session (or it has a message and was never opened). Plain logic.</summary>
    public static class ChatUnreadTracker
    {
        private static readonly Dictionary<string, long> LastSeen = new Dictionary<string, long>();
        private static readonly Dictionary<string, long> Newest = new Dictionary<string, long>();

        /// <summary>Records the newest message time (UTC ms, 0 = none) the client has observed for a channel.</summary>
        public static void Observe(string channelId, long newestUtcMs)
        {
            if (string.IsNullOrEmpty(channelId)) return;
            Newest[channelId] = newestUtcMs;
        }

        /// <summary>The channel was opened: everything up to <paramref name="newestUtcMs"/> counts as seen.</summary>
        public static void MarkSeen(string channelId, long newestUtcMs)
        {
            if (string.IsNullOrEmpty(channelId)) return;
            LastSeen[channelId] = newestUtcMs;
            Newest[channelId] = newestUtcMs;
        }

        public static bool HasUnread(string channelId)
        {
            if (string.IsNullOrEmpty(channelId) || !Newest.TryGetValue(channelId, out long newest) || newest <= 0) return false;
            return !LastSeen.TryGetValue(channelId, out long seen) || newest > seen;
        }

        /// <summary>MT-61: how many of the given channels have something unseen.</summary>
        public static int UnreadCount(System.Collections.Generic.IEnumerable<string> channelIds)
        {
            int n = 0;
            if (channelIds != null) foreach (string id in channelIds) if (HasUnread(id)) n++;
            return n;
        }

        public static void ResetForTests() { LastSeen.Clear(); Newest.Clear(); }
    }
}
