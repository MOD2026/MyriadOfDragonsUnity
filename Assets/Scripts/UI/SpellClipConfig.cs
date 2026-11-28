using System;
using System.Text;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    [Serializable]
    public sealed class SpellClipEntry
    {
        public string spellId;
        public string clip;
        public int impactMs = 1200;
        public string targets = "single";
    }

    [Serializable]
    public sealed class SpellClipFile
    {
        public SpellClipEntry[] entries;
    }

    internal static class SpellClipConfig
    {
        private static SpellClipEntry[] _entries;
        public static SpellClipEntry Find(string spellId)
        {
            Ensure();
            if (_entries == null) return null;
            string wanted = Normalize(spellId);
            foreach (SpellClipEntry entry in _entries)
                if (entry != null && Normalize(entry.spellId) == wanted) return entry;
            return null;
        }

        private static string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            var builder = new StringBuilder(value.Length);
            foreach (char c in value.ToLowerInvariant())
                if (c != '_' && !char.IsWhiteSpace(c)) builder.Append(c);
            return builder.ToString();
        }

        private static void Ensure()
        {
            if (_entries != null) return;
            TextAsset asset = Resources.Load<TextAsset>("Config/spell_clips");
            if (asset == null) { _entries = new SpellClipEntry[0]; return; }
            try { _entries = JsonUtility.FromJson<SpellClipFile>(asset.text)?.entries ?? new SpellClipEntry[0]; }
            catch (Exception) { _entries = new SpellClipEntry[0]; }
        }
    }
}
