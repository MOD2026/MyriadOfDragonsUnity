using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Order 3: the Chat language setting (Settings > Language > Chat language) drives the chat translation request. The target of every request is the chat language when one is chosen, else the game language.
    /// A translator sits behind <see cref="IChatTranslator"/>: the review build simulates it (labelled), a real build calls the Chat module's ChatTranslate route and shows nothing when the route does not answer (fail closed, never a made-up translation).</summary>
    public interface IChatTranslator
    {
        /// <summary>The message in <paramref name="targetLanguage"/>, or null when it could not be translated.</summary>
        Task<string> TranslateAsync(string text, string targetLanguage);
    }

    public static class ChatTranslation
    {
        public const string Endpoint = "ChatTranslate";

        /// <summary>The language a translation is asked for: the chosen Chat language, else the current game language.</summary>
        public static string TargetLanguage()
        {
            string chosen = ChatLanguagePref.Code;
            return string.IsNullOrEmpty(chosen) ? StringTable.Current : chosen;
        }

        /// <summary>The wire body of a request (the text and the target; no account data).</summary>
        public static Dictionary<string, object> BuildRequest(string text, string targetLanguage) =>
            new Dictionary<string, object> { { "text", text ?? string.Empty }, { "targetLanguage", targetLanguage ?? string.Empty } };

        private static IChatTranslator _override;
        public static void SetTranslatorForTests(IChatTranslator translator) { _override = translator; }

        public static IChatTranslator Translator => _override ?? (IsSimulated ? (IChatTranslator)new DemoChatTranslator() : new CloudChatTranslator());

        /// <summary>True when a translate icon should be offered: a translator is there to answer. A real build has the route off until the service is deployed.</summary>
        public static bool Available => _override != null || IsSimulated;

        /// <summary>True when the translator is the local fake one (review build or closed-test sandbox): the UI labels every result as a test translation.</summary>
        public static bool IsSimulated => _override == null && (MyriadOfDragons.Metagame.ReviewBuild.IsOn || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled);

        /// <summary>Asks for the translation of <paramref name="text"/> into <see cref="TargetLanguage"/>.</summary>
        public static Task<string> TranslateAsync(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return Task.FromResult<string>(null);
            return Translator.TranslateAsync(text, TargetLanguage());
        }
    }

    /// <summary>The review build's translator for the finite seeded demo conversation.</summary>
    public sealed class DemoChatTranslator : IChatTranslator
    {
        private const string ResourcePath = "Config/chat_demo_translations";
        private static bool _loaded;
        private static Dictionary<string, object> _translations;

        public Task<string> TranslateAsync(string text, string targetLanguage)
        {
            Dictionary<string, object> translations = LoadTranslations();
            if (translations == null || !translations.TryGetValue(text ?? string.Empty, out object entry) ||
                !(entry is Dictionary<string, object> languages) ||
                !languages.TryGetValue(targetLanguage ?? string.Empty, out object value) ||
                !(value is string translated) || string.IsNullOrWhiteSpace(translated))
                return Task.FromResult<string>(null);

            return Task.FromResult(translated);
        }

        private static Dictionary<string, object> LoadTranslations()
        {
            if (_loaded) return _translations;
            _loaded = true;
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset != null && MyriadOfDragons.Metagame.MiniJson.TryParse(asset.text, out object parsed))
                _translations = parsed as Dictionary<string, object>;
            return _translations;
        }
    }

    /// <summary>The real translator: the Chat module's ChatTranslate route through the Realm adapter (same timeout, same flags). Any failure returns null.</summary>
    public sealed class CloudChatTranslator : IChatTranslator
    {
        [Serializable] private sealed class Reply { public string code; public string text; }

        public async Task<string> TranslateAsync(string text, string targetLanguage)
        {
            Reply r = await MyriadOfDragons.Realm.RealmCloudCode.CallRawAsync<Reply>(ChatTranslation.Endpoint, ChatTranslation.BuildRequest(text, targetLanguage));
            if (r == null || string.IsNullOrEmpty(r.text)) return null;
            if (!string.IsNullOrEmpty(r.code) && !string.Equals(r.code, "Success", StringComparison.OrdinalIgnoreCase)) return null;
            return r.text;
        }
    }
}
