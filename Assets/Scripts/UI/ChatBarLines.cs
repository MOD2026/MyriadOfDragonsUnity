using System.Collections.Generic;
using System.Text;
using MyriadOfDragons.Metagame;

namespace MyriadOfDragons.UI
{
    /// <summary>Pure composer for Home's compact chat bar: turns the gateway's message list into at most N short single lines.
    /// Read-only and presentation-only. Every line comes from a real message the gateway returned: nothing is invented, a message
    /// with no text is skipped, and the sender is the same alias-only label the full chat screen uses ("You" for the player's own
    /// account, otherwise a neutral generated marker) - never the raw account id.</summary>
    public static class ChatBarLines
    {
        public const int DefaultMaxChars = 56;

        /// <param name="newestFirst">The gateway order (newest first).</param>
        /// <param name="ownAccountId">The signed-in account id, when known; messages from it read "You".</param>
        /// <returns>Exactly <paramref name="maxLines"/> strings, oldest at the top and the newest last; unused slots are empty.</returns>
        public static string[] Compose(IList<ChatMessageDto> newestFirst, string ownAccountId, int maxLines, int maxChars = DefaultMaxChars)
        {
            var lines = new string[maxLines < 0 ? 0 : maxLines];
            for (int i = 0; i < lines.Length; i++) lines[i] = string.Empty;
            if (newestFirst == null || lines.Length == 0) return lines;

            var picked = new List<string>();
            for (int i = 0; i < newestFirst.Count && picked.Count < lines.Length; i++)
            {
                ChatMessageDto m = newestFirst[i];
                string text = OneLine(m != null ? m.text : null, maxChars);
                if (text.Length == 0) continue; // never a bare alias with nothing said
                bool own = !string.IsNullOrEmpty(ownAccountId) && m.senderAccountId == ownAccountId;
                string alias = own ? "You" : ChatSocialPresenter.AliasOf(m);
                picked.Add(alias + ": " + text);
            }

            // picked is newest-first; show oldest first so the newest sits at the bottom.
            for (int i = 0; i < picked.Count; i++) lines[i] = picked[picked.Count - 1 - i];
            return lines;
        }

        /// <summary>Collapses whitespace/newlines to single spaces and truncates with an ellipsis.</summary>
        public static string OneLine(string text, int maxChars)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var sb = new StringBuilder(text.Length);
            bool space = false;
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
            }
            string s = sb.ToString();
            return maxChars > 1 && s.Length > maxChars ? s.Substring(0, maxChars - 1) + "…" : s;
        }
    }
}
