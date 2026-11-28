using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-511: the extra Y rotation of a 3D card figure on the Battle board, as DATA (Resources/Config/figure_facing.json: entries of card id and degrees, default 0), added to the one global facing rule
    /// (<c>BattleFigure3D.TryAttach</c>: 200 degrees on the player's side, 160 on the enemy's). A figure whose GLB arrived facing another way is fixed by a JSON edit, not by code.
    /// </summary>
    public static class FigureFacing
    {
        public const string Resource = "Config/figure_facing";

        [System.Serializable] public sealed class Entry { public string id; public float yaw; public float size = 1f; public bool measured; }
        [System.Serializable] public sealed class File { public Entry[] entries; }

        private static System.Collections.Generic.Dictionary<string, float> _current;
        private static System.Collections.Generic.Dictionary<string, float> _sizes;
        private static readonly System.Collections.Generic.HashSet<string> DefaultLogged = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        private static readonly System.Collections.Generic.HashSet<string> DuplicateLogged = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        private static readonly System.Collections.Generic.HashSet<string> RegisteredLogged = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        public static void ResetForTests() { _current = null; _sizes = null; DefaultLogged.Clear(); DuplicateLogged.Clear(); RegisteredLogged.Clear(); }

        private static System.Collections.Generic.Dictionary<string, float> Current
        {
            get
            {
                if (_current == null) { TextAsset ta = Resources.Load<TextAsset>(Resource); _sizes = new System.Collections.Generic.Dictionary<string, float>(System.StringComparer.Ordinal); _current = ParseInternal(ta != null ? ta.text : null, _sizes); }
                return _current;
            }
        }

        /// <summary>The table of a file's text; a missing, empty or broken file is an empty table (every card 0).</summary>
        public static System.Collections.Generic.Dictionary<string, float> Parse(string json)
        {
            return ParseInternal(json, null);
        }

        private static System.Collections.Generic.Dictionary<string, float> ParseInternal(string json, System.Collections.Generic.Dictionary<string, float> sizes)
        {
            var table = new System.Collections.Generic.Dictionary<string, float>(System.StringComparer.Ordinal);
            if (string.IsNullOrEmpty(json)) return table;
            File f = null;
            try { f = JsonUtility.FromJson<File>(json); } catch (System.Exception) { f = null; }
            if (f == null || f.entries == null) return table;
            foreach (Entry e in f.entries)
            {
                if (e == null || string.IsNullOrEmpty(e.id)) continue;
                if (table.ContainsKey(e.id))
                {
                    if (DuplicateLogged.Add(e.id)) Debug.Log("[FIGFACING] duplicate id=" + e.id);
                    continue;
                }
                table.Add(e.id, e.yaw);
                if (sizes != null) sizes.Add(e.id, e.size > 0f ? e.size : 1f);
            }
            return table;
        }

        /// <summary>Extra degrees of a card id in a table; 0 when it is not listed.</summary>
        public static float ExtraYaw(System.Collections.Generic.Dictionary<string, float> table, string cardId)
        {
            return table != null && cardId != null && table.TryGetValue(cardId, out float yaw) ? yaw : 0f;
        }

        /// <summary>Extra degrees of a card id in the shipped table.</summary>
        public static float ExtraYaw(string cardId)
        {
            float yaw = ExtraYaw(Current, cardId);
            if (!string.IsNullOrEmpty(cardId) && !Current.ContainsKey(cardId) && DefaultLogged.Add(cardId))
                Debug.Log("[FIGFACING] default id=" + cardId + " yaw=0 factor=1.0");
            return yaw;
        }

        public static float SizeFactor(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return 1f;
            Current.ContainsKey(cardId);
            float size;
            return _sizes != null && _sizes.TryGetValue(cardId, out size) ? size : 1f;
        }

        public static void LogConfigured(string cardId)
        {
            if (string.IsNullOrEmpty(cardId) || !RegisteredLogged.Add(cardId)) return;
            float size = SizeFactor(cardId);
            Debug.Log("[FIGFACING] id=" + cardId + " yaw=" + ExtraYaw(cardId).ToString("0.##") + " size=" + size.ToString("0.##") + " measured=false");
        }
    }
}
