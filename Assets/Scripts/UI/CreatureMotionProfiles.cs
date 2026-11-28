using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    public static class CreatureMotionProfiles
    {
        internal const string ShaderLabel = "per-figure-transform";
        private sealed class FileData { public Entry[] entries; }
        [Serializable] public sealed class Entry { public string id; public string type; public float runOutSeconds = 1f; public float attackASeconds = 0.6f; public float attackBSeconds = 0.6f; public float hitSeconds = 0.3f; public float deathSeconds = 2f; public float idleSeconds = 2.4f; public float bobCm = 0.04f; public float recoilCm = 0.1f; public float tiltDegrees = 4f; }
        private static readonly Dictionary<string, Entry> Profiles = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded;

        internal static string TypeFor(string id)
        {
            Load();
            if (id != null && Profiles.TryGetValue(id, out Entry profile)) return profile.type;
            return "none";
        }

        public static Entry For(string id) { Load(); return id != null && Profiles.TryGetValue(id, out Entry profile) ? profile : null; }
        public static float Loop01(float elapsed, float duration) { if (duration <= 0f) return 0f; float u = (elapsed / duration) % 1f; return u < 0f ? u + 1f : u; }
        public static float PingPong01(float elapsed, float duration) { float u = Loop01(elapsed, duration); return u < 0.5f ? u * 2f : 2f - u * 2f; }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            TextAsset asset = Resources.Load<TextAsset>("Config/creature_motion");
            if (asset == null) return;
            try
            {
                FileData data = JsonUtility.FromJson<FileData>(asset.text);
                if (data?.entries == null) return;
                foreach (Entry entry in data.entries)
                    if (!string.IsNullOrEmpty(entry?.id) && !string.IsNullOrEmpty(entry.type)) Profiles[entry.id] = entry;
            }
            catch (Exception) { /* malformed optional data keeps the static-mesh fallback */ }
        }
    }
}
