using System.Collections.Generic;
using MyriadOfDragons.Metagame;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-82: the language filter of the Chat screen. The chips (ALL and one per offered language) set <see cref="Code"/>; the channel then shows the messages written in that language, plus every message whose language is unknown. It is a view setting kept on the device (PlayerPrefs), separate from the Chat language of Settings, which is the language messages are translated into.</summary>
    public static class ChatLanguageFilter
    {
        private const string Key = "mod.chat.filter";

        /// <summary>Empty = every language.</summary>
        public static string Code
        {
            get => PlayerPrefs.GetString(Key, string.Empty);
            set { PlayerPrefs.SetString(Key, value ?? string.Empty); PlayerPrefs.Save(); }
        }

        /// <summary>True when a message in <paramref name="messageLang"/> passes <paramref name="filterCode"/>.</summary>
        public static bool Matches(string messageLang, string filterCode)
        {
            if (string.IsNullOrEmpty(filterCode) || string.IsNullOrEmpty(messageLang)) return true;
            string a = StringTable.Canonical(messageLang) ?? messageLang, b = StringTable.Canonical(filterCode) ?? filterCode;
            return string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);
        }

        public static List<ChatMessageDto> Apply(IEnumerable<ChatMessageDto> messages, string filterCode)
        {
            var list = new List<ChatMessageDto>();
            if (messages == null) return list;
            foreach (ChatMessageDto m in messages) if (m != null && Matches(m.lang, filterCode)) list.Add(m);
            return list;
        }

        /// <summary>The two-letter chip label of a language code.</summary>
        public static string ShortLabel(string code)
        {
            if (string.IsNullOrEmpty(code)) return string.Empty;
            return code.Length <= 2 ? code.ToUpperInvariant() : code.Substring(0, 2).ToUpperInvariant();
        }
    }
}
